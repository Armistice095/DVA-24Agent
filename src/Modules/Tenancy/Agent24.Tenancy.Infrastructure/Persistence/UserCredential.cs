using Agent24.SharedKernel;

namespace Agent24.Tenancy.Infrastructure.Persistence;

/// <summary>Identifiants de connexion d'un utilisateur (hash de mot de passe).</summary>
public sealed class UserCredential : TenantEntity<Guid>
{
    private UserCredential(Guid id, Guid tenantId, Guid tenantUserId, string passwordHash)
        : base(id)
    {
        AssignTenant(tenantId);
        TenantUserId = tenantUserId;
        PasswordHash = passwordHash;
    }

    private UserCredential()
    {
    }

    public Guid TenantUserId { get; private set; }
    public string PasswordHash { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; private set; }

    public static UserCredential Create(Guid id, Guid tenantId, Guid tenantUserId, string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
        {
            throw new ArgumentException("Le hash de mot de passe est requis.", nameof(passwordHash));
        }

        return new UserCredential(id, tenantId, tenantUserId, passwordHash);
    }

    public void UpdatePassword(string newPasswordHash)
    {
        if (string.IsNullOrWhiteSpace(newPasswordHash))
        {
            throw new ArgumentException("Le hash de mot de passe est requis.", nameof(newPasswordHash));
        }

        PasswordHash = newPasswordHash;
        UpdatedAt = DateTime.UtcNow;
    }
}
