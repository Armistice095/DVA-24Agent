using Agent24.SharedKernel;

namespace Agent24.Tenancy.Domain;

/// <summary>Utilisateur rattaché à un tenant.</summary>
public sealed class TenantUser : TenantAggregateRoot<Guid>
{
    private TenantUser(Guid id, Guid tenantId, string email, TenantRole role)
        : base(id)
    {
        AssignTenant(tenantId);
        Email = email;
        Role = role;
        IsActive = true;
        CreatedAt = DateTime.UtcNow;
    }

    /// <summary>Constructeur réservé à l'ORM.</summary>
    private TenantUser()
    {
    }

    public string Email { get; private set; } = string.Empty;
    public TenantRole Role { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public static TenantUser Create(Guid id, Guid tenantId, string email, TenantRole role)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new ArgumentException("L'email est requis.", nameof(email));
        }

        return new TenantUser(id, tenantId, email.Trim().ToLowerInvariant(), role);
    }

    public void UpdateRole(TenantRole role) => Role = role;

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
