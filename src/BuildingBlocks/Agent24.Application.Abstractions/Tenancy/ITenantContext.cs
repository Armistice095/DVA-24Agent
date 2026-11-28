namespace Agent24.Application.Abstractions.Tenancy;

/// <summary>Tenant courant de l'opération en cours (requête HTTP, message consommé, tâche planifiée).</summary>
public interface ITenantContext
{
    Guid? TenantId { get; }

    bool IsResolved => TenantId.HasValue;

    Guid RequiredTenantId =>
        TenantId ?? throw new InvalidOperationException("Aucun tenant n'est résolu pour l'opération en cours.");
}
