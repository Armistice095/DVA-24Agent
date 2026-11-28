using Agent24.Application.Abstractions.Tenancy;
using Agent24.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Agent24.Infrastructure.Core.Persistence;

/// <summary>
/// À chaque sauvegarde : renseigne le TenantId des nouvelles entités, et refuse toute écriture
/// qui toucherait une entité d'un autre tenant ou tenterait de changer un TenantId.
/// </summary>
public sealed class TenantSaveChangesInterceptor(ITenantContext tenantContext) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Enforce(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Enforce(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void Enforce(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var entries = context.ChangeTracker.Entries<ITenantOwned>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();

        if (entries.Count == 0)
        {
            return;
        }

        var tenantId = tenantContext.TenantId
            ?? throw new InvalidOperationException("Aucun tenant n'est résolu : écriture refusée.");

        foreach (var entry in entries)
        {
            if (entry.State == EntityState.Added)
            {
                // Lève une exception si l'entité porte déjà un autre tenant (le TenantId est verrouillé).
                entry.Entity.AssignTenant(tenantId);
                continue;
            }

            if (entry.Entity.TenantId != tenantId)
            {
                throw new InvalidOperationException(
                    $"Écriture inter-tenant refusée sur {entry.Metadata.ClrType.Name}.");
            }

            if (entry.State == EntityState.Modified && entry.Property(nameof(ITenantOwned.TenantId)).IsModified)
            {
                throw new InvalidOperationException(
                    $"Le TenantId de {entry.Metadata.ClrType.Name} ne peut pas être modifié.");
            }
        }
    }
}
