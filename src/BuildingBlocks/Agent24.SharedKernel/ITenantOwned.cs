namespace Agent24.SharedKernel;

/// <summary>
/// Objet appartenant à un tenant. Le TenantId est renseigné par l'infrastructure (intercepteur de sauvegarde)
/// puis verrouillé : il ne peut plus changer.
/// </summary>
public interface ITenantOwned
{
    Guid TenantId { get; }

    void AssignTenant(Guid tenantId);
}

internal static class TenantGuard
{
    public static Guid Assign(Guid current, Guid incoming)
    {
        if (incoming == Guid.Empty)
        {
            throw new ArgumentException("Le TenantId ne peut pas être vide.", nameof(incoming));
        }

        if (current != Guid.Empty && current != incoming)
        {
            throw new InvalidOperationException("Le TenantId est verrouillé : il ne peut pas être modifié.");
        }

        return incoming;
    }
}

/// <summary>Racine d'agrégat rattachée à un tenant.</summary>
public abstract class TenantAggregateRoot<TId> : AggregateRoot<TId>, ITenantOwned
    where TId : notnull
{
    protected TenantAggregateRoot(TId id)
        : base(id)
    {
    }

    /// <summary>Constructeur réservé à l'ORM.</summary>
    protected TenantAggregateRoot()
    {
    }

    public Guid TenantId { get; private set; }

    public void AssignTenant(Guid tenantId) => TenantId = TenantGuard.Assign(TenantId, tenantId);
}

/// <summary>Entité (non racine) rattachée à un tenant.</summary>
public abstract class TenantEntity<TId> : Entity<TId>, ITenantOwned
    where TId : notnull
{
    protected TenantEntity(TId id)
        : base(id)
    {
    }

    /// <summary>Constructeur réservé à l'ORM.</summary>
    protected TenantEntity()
    {
    }

    public Guid TenantId { get; private set; }

    public void AssignTenant(Guid tenantId) => TenantId = TenantGuard.Assign(TenantId, tenantId);
}
