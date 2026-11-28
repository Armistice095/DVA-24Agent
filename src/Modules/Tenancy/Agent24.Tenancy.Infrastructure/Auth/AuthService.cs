using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Agent24.Infrastructure.Core.Auth;
using Agent24.Infrastructure.Core.Tenancy;
using Agent24.SharedKernel;
using Agent24.Tenancy.Application.Auth;
using Agent24.Tenancy.Domain;
using Agent24.Tenancy.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Agent24.Tenancy.Infrastructure.Auth;

/// <summary>
/// Authentification : validation des identifiants, émission et rotation des jetons, réinitialisation du mot de passe.
/// Ces opérations démarrent sans tenant : le service le retrouve (<see cref="AuthLookup"/>), le fixe sur la portée
/// (<see cref="TenantContext"/>), puis tout le reste passe par la RLS et le filtre EF habituels.
/// </summary>
public sealed class AuthService(
    TenancyDbContext dbContext,
    TenantContext tenantContext,
    IOptions<JwtOptions> jwtOptions,
    ITimeProvider timeProvider,
    IPasswordResetNotifier resetNotifier,
    ILogger<AuthService> logger) : IAuthService
{
    private static readonly TimeSpan ResetTokenLifetime = TimeSpan.FromHours(1);

    private static readonly PasswordHasher<TenantUser> PasswordHasher = new();

    // Hash factice vérifié quand le compte n'existe pas : le temps de réponse ne révèle pas l'existence d'un e-mail.
    private static readonly string DummyHash = PasswordHasher.HashPassword(null!, "mot-de-passe-factice-0123456789");

    private static readonly Error InvalidCredentials =
        Error.Unauthorized("auth.invalid_credentials", "Email ou mot de passe invalide.");

    private static readonly Error InvalidRefreshToken =
        Error.Unauthorized("auth.invalid_refresh_token", "Session expirée ou invalide : reconnectez-vous.");

    private static readonly Error InvalidResetToken =
        Error.Validation("auth.invalid_reset_token", "Ce lien de réinitialisation est invalide ou expiré.");

    private static readonly Error TenantInactive =
        Error.Forbidden("auth.tenant_inactive", "Ce compte entreprise est désactivé.");

    public async Task<Result<LoginResult>> LoginAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password) || password.Length > PasswordPolicy.MaxLength)
        {
            return InvalidCredentials;
        }

        var normalizedEmail = email.Trim().ToLowerInvariant();
        var tenantId = await AuthLookup.ResolveLoginTenantAsync(dbContext, normalizedEmail, cancellationToken);

        if (tenantId is null || !TryEnterTenant(tenantId.Value))
        {
            _ = PasswordHasher.VerifyHashedPassword(null!, DummyHash, password);
            return InvalidCredentials;
        }

        var user = await dbContext.TenantUsers
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail && u.IsActive, cancellationToken);

        var credential = user is null
            ? null
            : await dbContext.UserCredentials.FirstOrDefaultAsync(c => c.TenantUserId == user.Id, cancellationToken);

        if (user is null || credential is null)
        {
            _ = PasswordHasher.VerifyHashedPassword(null!, DummyHash, password);
            return InvalidCredentials;
        }

        var verification = PasswordHasher.VerifyHashedPassword(user, credential.PasswordHash, password);
        if (verification == PasswordVerificationResult.Failed)
        {
            return InvalidCredentials;
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            credential.UpdatePassword(PasswordHasher.HashPassword(user, password));
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        if (!await IsTenantActiveAsync(user.TenantId, cancellationToken))
        {
            return TenantInactive;
        }

        var options = Options();
        var now = timeProvider.UtcNow;
        var refreshToken = TokenHasher.NewToken();

        dbContext.RefreshTokens.Add(NewRefreshToken(user, refreshToken, options, now));
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(ToLoginResult(user, refreshToken, options, now));
    }

    public async Task<Result<LoginResult>> RefreshAsync(
        string refreshToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return InvalidRefreshToken;
        }

        var hash = TokenHasher.Hash(refreshToken.Trim());
        var tenantId = await AuthLookup.ResolveRefreshTenantAsync(dbContext, hash, cancellationToken);

        if (tenantId is null || !TryEnterTenant(tenantId.Value))
        {
            return InvalidRefreshToken;
        }

        var now = timeProvider.UtcNow;
        var stored = await dbContext.RefreshTokens
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);

        if (stored is null)
        {
            return InvalidRefreshToken;
        }

        if (stored.RevokedAt is not null)
        {
            // Jeton déjà échangé : il a peut-être été volé. On ferme toutes les sessions de l'utilisateur.
            await RevokeAllRefreshTokensAsync(stored.TenantUserId, now, cancellationToken);
            return InvalidRefreshToken;
        }

        if (!stored.IsActiveAt(now))
        {
            return InvalidRefreshToken;
        }

        var user = await dbContext.TenantUsers
            .FirstOrDefaultAsync(u => u.Id == stored.TenantUserId && u.IsActive, cancellationToken);

        if (user is null)
        {
            return InvalidRefreshToken;
        }

        if (!await IsTenantActiveAsync(user.TenantId, cancellationToken))
        {
            return TenantInactive;
        }

        var options = Options();
        var newRefreshToken = TokenHasher.NewToken();

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        // Révocation atomique : si deux requêtes présentent le même jeton, une seule l'emporte.
        var newHash = TokenHasher.Hash(newRefreshToken);
        var revoked = await dbContext.RefreshTokens
            .Where(t => t.Id == stored.Id && t.RevokedAt == null)
            .ExecuteUpdateAsync(
                s => s.SetProperty(t => t.RevokedAt, (DateTime?)now)
                      .SetProperty(t => t.ReplacedByTokenHash, newHash),
                cancellationToken);

        if (revoked == 0)
        {
            return InvalidRefreshToken;
        }

        dbContext.RefreshTokens.Add(NewRefreshToken(user, newRefreshToken, options, now));
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result.Success(ToLoginResult(user, newRefreshToken, options, now));
    }

    public async Task<Result> ForgotPasswordAsync(string email, CancellationToken cancellationToken = default)
    {
        // Même réponse que l'e-mail existe ou non.
        if (string.IsNullOrWhiteSpace(email))
        {
            return Result.Success();
        }

        var normalizedEmail = email.Trim().ToLowerInvariant();
        var tenantId = await AuthLookup.ResolveLoginTenantAsync(dbContext, normalizedEmail, cancellationToken);

        if (tenantId is null || !TryEnterTenant(tenantId.Value))
        {
            return Result.Success();
        }

        var user = await dbContext.TenantUsers
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail && u.IsActive, cancellationToken);

        if (user is null)
        {
            return Result.Success();
        }

        var now = timeProvider.UtcNow;
        var expiresAt = now.Add(ResetTokenLifetime);
        var resetToken = TokenHasher.NewToken();

        // Une seule demande valide à la fois.
        await dbContext.PasswordResetTokens
            .Where(t => t.TenantUserId == user.Id && t.UsedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, (DateTime?)now), cancellationToken);

        dbContext.PasswordResetTokens.Add(PasswordResetToken.Create(
            Guid.NewGuid(),
            user.TenantId,
            user.Id,
            TokenHasher.Hash(resetToken),
            expiresAt));
        await dbContext.SaveChangesAsync(cancellationToken);

        try
        {
            await resetNotifier.NotifyAsync(user.Email, resetToken, expiresAt, cancellationToken);
        }
        catch (Exception ex)
        {
            // Une panne d'envoi ne doit pas révéler que le compte existe : on journalise et on répond comme d'habitude.
            logger.LogError(ex, "Échec de l'envoi du jeton de réinitialisation.");
        }

        return Result.Success();
    }

    public async Task<Result> ResetPasswordAsync(
        string resetToken,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(resetToken))
        {
            return Result.Failure(InvalidResetToken);
        }

        var passwordError = PasswordPolicy.Validate(newPassword);
        if (passwordError is not null)
        {
            return Result.Failure(passwordError);
        }

        var hash = TokenHasher.Hash(resetToken.Trim());
        var tenantId = await AuthLookup.ResolveResetTenantAsync(dbContext, hash, cancellationToken);

        if (tenantId is null || !TryEnterTenant(tenantId.Value))
        {
            return Result.Failure(InvalidResetToken);
        }

        var now = timeProvider.UtcNow;
        var stored = await dbContext.PasswordResetTokens
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);

        if (stored is null || !stored.IsActiveAt(now))
        {
            return Result.Failure(InvalidResetToken);
        }

        var user = await dbContext.TenantUsers
            .FirstOrDefaultAsync(u => u.Id == stored.TenantUserId && u.IsActive, cancellationToken);

        if (user is null)
        {
            return Result.Failure(InvalidResetToken);
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        // Consommation atomique : un jeton ne sert qu'une fois, même si deux requêtes arrivent ensemble.
        var consumed = await dbContext.PasswordResetTokens
            .Where(t => t.Id == stored.Id && t.UsedAt == null && t.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, (DateTime?)now), cancellationToken);

        if (consumed == 0)
        {
            return Result.Failure(InvalidResetToken);
        }

        var passwordHash = PasswordHasher.HashPassword(user, newPassword);
        var credential = await dbContext.UserCredentials
            .FirstOrDefaultAsync(c => c.TenantUserId == user.Id, cancellationToken);

        if (credential is null)
        {
            dbContext.UserCredentials.Add(UserCredential.Create(Guid.NewGuid(), user.TenantId, user.Id, passwordHash));
        }
        else
        {
            credential.UpdatePassword(passwordHash);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        // Un changement de mot de passe ferme toutes les sessions ouvertes.
        await RevokeAllRefreshTokensAsync(user.Id, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result.Success();
    }

    private JwtOptions Options()
    {
        var options = jwtOptions.Value;
        options.EnsureValid();
        return options;
    }

    /// <summary>
    /// Fixe le tenant de la portée. Refuse si la requête porte déjà le jeton d'un AUTRE tenant
    /// (le tenant d'une portée ne change jamais).
    /// </summary>
    private bool TryEnterTenant(Guid tenantId)
    {
        if (tenantContext.TenantId is { } current && current != tenantId)
        {
            return false;
        }

        tenantContext.SetTenant(tenantId);
        return true;
    }

    private Task<bool> IsTenantActiveAsync(Guid tenantId, CancellationToken cancellationToken) =>
        dbContext.Tenants.AnyAsync(t => t.Id == tenantId && t.IsActive, cancellationToken);

    private Task<int> RevokeAllRefreshTokensAsync(Guid tenantUserId, DateTime now, CancellationToken cancellationToken) =>
        dbContext.RefreshTokens
            .Where(t => t.TenantUserId == tenantUserId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, (DateTime?)now), cancellationToken);

    private static RefreshToken NewRefreshToken(TenantUser user, string rawToken, JwtOptions options, DateTime now) =>
        RefreshToken.Create(
            Guid.NewGuid(),
            user.TenantId,
            user.Id,
            TokenHasher.Hash(rawToken),
            now.AddDays(options.RefreshTokenDays));

    private static LoginResult ToLoginResult(TenantUser user, string refreshToken, JwtOptions options, DateTime now)
    {
        var expiresAt = now.AddMinutes(options.AccessTokenMinutes);

        return new LoginResult(
            CreateAccessToken(user, options, now, expiresAt),
            refreshToken,
            expiresAt,
            user.TenantId,
            user.Id,
            user.Email,
            user.Role);
    }

    /// <summary>Claims : <c>sub</c>, <c>email</c>, <c>role</c>, <c>tenant_id</c>, <c>jti</c>, <c>iat</c> (noms courts, sans conversion).</summary>
    private static string CreateAccessToken(TenantUser user, JwtOptions options, DateTime now, DateTime expiresAt)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Key));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim("role", user.Role.ToString()),
            new Claim(TenantResolutionMiddleware.ClaimType, user.TenantId.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim(
                JwtRegisteredClaimNames.Iat,
                new DateTimeOffset(now).ToUnixTimeSeconds().ToString(),
                ClaimValueTypes.Integer64),
        };

        var token = new JwtSecurityToken(
            issuer: options.Issuer,
            audience: options.Audience,
            claims: claims,
            notBefore: now,
            expires: expiresAt,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

/// <summary>Fourniture de l'heure actuelle (injectable pour les tests).</summary>
public interface ITimeProvider
{
    DateTime UtcNow { get; }
}

/// <summary>Implémentation par défaut d'ITimeProvider.</summary>
public sealed class SystemTimeProvider : ITimeProvider
{
    public DateTime UtcNow => DateTime.UtcNow;
}
