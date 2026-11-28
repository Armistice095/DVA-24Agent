using Agent24.Application.Abstractions.Tenancy;

namespace Agent24.Infrastructure.Core.Tenancy;

/// <summary>
/// Tenant courant d'une portée (requête HTTP, message consommé, tâche planifiée).
/// Il se fixe une seule fois : changer de tenant dans la même portée est interdit,
/// il faut ouvrir une nouvelle portée.
/// </summary>
public sealed class TenantContext : ITenantContext
{
    public Guid? TenantId { get; private set; }

    public void SetTenant(Guid tenantId)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("Le TenantId ne peut pas être vide.", nameof(tenantId));
        }

        if (TenantId.HasValue && TenantId.Value != tenantId)
        {
            throw new InvalidOperationException(
                "Le tenant de cette portée est déjà fixé : ouvrir une nouvelle portée pour changer de tenant.");
        }

        TenantId = tenantId;
    }
}
