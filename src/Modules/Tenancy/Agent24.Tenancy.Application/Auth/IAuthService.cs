using Agent24.SharedKernel;
using Agent24.Tenancy.Domain;

namespace Agent24.Tenancy.Application.Auth;

/// <summary>
/// Contrat du service d'authentification (mot de passe, JWT, refresh tokens, réinitialisation).
/// Ces opérations s'exécutent AVANT que le tenant soit connu : elles ne passent donc pas par le dispatcher
/// (dont les behaviors exigent un tenant résolu) ; le service résout lui-même le tenant de l'utilisateur.
/// </summary>
public interface IAuthService
{
    /// <summary>Connecte un utilisateur et retourne un jeton d'accès + refresh token.</summary>
    Task<Result<LoginResult>> LoginAsync(string email, string password, CancellationToken cancellationToken = default);

    /// <summary>Échange un refresh token valide contre un nouveau couple de jetons (rotation, usage unique).</summary>
    Task<Result<LoginResult>> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);

    /// <summary>
    /// Demande de réinitialisation : le jeton est transmis à l'utilisateur par <see cref="IPasswordResetNotifier"/>,
    /// jamais à l'appelant. Réussit toujours, que l'e-mail existe ou non (pas de fuite d'existence de compte).
    /// </summary>
    Task<Result> ForgotPasswordAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>Fixe un nouveau mot de passe avec un jeton de réinitialisation (usage unique) et ferme les sessions ouvertes.</summary>
    Task<Result> ResetPasswordAsync(string resetToken, string newPassword, CancellationToken cancellationToken = default);
}

/// <summary>Résultat d'une authentification réussie.</summary>
public sealed record LoginResult(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAt,
    Guid TenantId,
    Guid UserId,
    string TenantUserEmail,
    TenantRole Role);

/// <summary>
/// Transmet le jeton de réinitialisation à son propriétaire (e-mail en production).
/// Abstraction : le fournisseur d'envoi reste interchangeable (principe 5).
/// </summary>
public interface IPasswordResetNotifier
{
    Task NotifyAsync(string email, string resetToken, DateTime expiresAt, CancellationToken cancellationToken = default);
}
