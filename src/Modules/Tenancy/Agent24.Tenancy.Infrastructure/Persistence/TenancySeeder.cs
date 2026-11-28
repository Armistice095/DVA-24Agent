using Agent24.Infrastructure.Core.Integration;
using Agent24.Infrastructure.Core.Persistence;
using Agent24.Infrastructure.Core.Tenancy;
using Agent24.Tenancy.Application.Auth;
using Agent24.Tenancy.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Agent24.Tenancy.Infrastructure.Persistence;

/// <summary>Résultat du remplissage : l'identifiant du tenant et s'il vient d'être créé.</summary>
public sealed record SeedResult(Guid TenantId, bool Created);

/// <summary>
/// Crée un tenant et son premier utilisateur Owner, avec un vrai hash de mot de passe (impossible en SQL pur).
/// Idempotent : si l'e-mail existe déjà, ne touche à rien. Le mot de passe vient de l'appelant, jamais du code.
/// Utilise le rôle applicatif (RLS active) : le tenant est fixé avant la moindre écriture.
/// </summary>
public static class TenancySeeder
{
    public static async Task<SeedResult> SeedAsync(
        string appConnectionString,
        string tenantName,
        string ownerEmail,
        string ownerPassword,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantName);
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerEmail);

        var passwordError = PasswordPolicy.Validate(ownerPassword);
        if (passwordError is not null)
        {
            throw new InvalidOperationException(passwordError.Message);
        }

        var email = ownerEmail.Trim().ToLowerInvariant();
        var tenantContext = new TenantContext();
        var options = new DbContextOptionsBuilder<TenancyDbContext>()
            .UseNpgsql(appConnectionString)
            .AddInterceptors(new TenantConnectionInterceptor(tenantContext), new TenantSaveChangesInterceptor(tenantContext))
            .Options;

        await using var db = new TenancyDbContext(options, tenantContext, new MessageContext());

        var existing = await AuthLookup.ResolveLoginTenantAsync(db, email, cancellationToken);
        if (existing is { } existingTenantId)
        {
            return new SeedResult(existingTenantId, false);
        }

        var tenantId = Guid.NewGuid();
        tenantContext.SetTenant(tenantId);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Une sauvegarde par entité : les clés étrangères imposent l'ordre tenant → utilisateur → identifiants.
        var tenant = Domain.Tenant.Create(tenantId, tenantName, tenantName, email);
        tenant.AssignTenant(tenantId);
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync(cancellationToken);

        var user = TenantUser.Create(Guid.NewGuid(), tenantId, email, TenantRole.Owner);
        db.TenantUsers.Add(user);
        await db.SaveChangesAsync(cancellationToken);

        var hash = new PasswordHasher<TenantUser>().HashPassword(user, ownerPassword);
        db.UserCredentials.Add(UserCredential.Create(Guid.NewGuid(), tenantId, user.Id, hash));
        await db.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return new SeedResult(tenantId, true);
    }
}
