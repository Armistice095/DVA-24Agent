using Agent24.SharedKernel;

namespace Agent24.Tenancy.Domain;

/// <summary>Tenant (entreprise cliente), racine d'agrégat multi-tenant sur elle-même.</summary>
public sealed class Tenant : TenantAggregateRoot<Guid>
{
    private Tenant(Guid id, string name, string? tradeName, string? email)
        : base(id)
    {
        Name = name;
        TradeName = tradeName;
        Email = email;
        IsActive = true;
        CreatedAt = DateTime.UtcNow;
    }

    /// <summary>Constructeur réservé à l'ORM.</summary>
    private Tenant()
    {
    }

    public string Name { get; private set; } = string.Empty;
    public string? TradeName { get; private set; }
    public string? Email { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public static Tenant Create(Guid id, string name, string? tradeName = null, string? email = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Le nom du tenant est requis.", nameof(name));
        }

        return new Tenant(id, name.Trim(), tradeName, email);
    }

    public void Update(string name, string? tradeName, string? email)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Le nom du tenant est requis.", nameof(name));
        }

        Name = name.Trim();
        TradeName = tradeName;
        Email = email;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
