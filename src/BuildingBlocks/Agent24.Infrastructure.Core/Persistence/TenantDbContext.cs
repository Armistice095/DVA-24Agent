using System.Reflection;
using Agent24.Application.Abstractions.Tenancy;
using Agent24.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Agent24.Infrastructure.Core.Persistence;

/// <summary>
/// Base des DbContext des modules. Première barrière d'isolation (la seconde est la Row-Level Security) :
/// chaque entité implémentant ITenantOwned reçoit un filtre global sur le tenant courant.
/// Sans tenant résolu, le filtre ne laisse passer aucune ligne (échec fermé).
/// </summary>
public abstract class TenantDbContext(DbContextOptions options, ITenantContext tenantContext) : DbContext(options)
{
    private static readonly MethodInfo ApplyFilterMethod = typeof(TenantDbContext)
        .GetMethod(nameof(ApplyTenantFilter), BindingFlags.Instance | BindingFlags.NonPublic)!;

    // Lue par le filtre global : EF la réévalue pour chaque instance de contexte.
    private Guid CurrentTenantId => tenantContext.TenantId ?? Guid.Empty;

    /// <summary>Configuration du modèle propre au module (tables, colonnes, relations).</summary>
    protected abstract void ConfigureModel(ModelBuilder modelBuilder);

    protected sealed override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Les événements de domaine sont du transitoire, jamais persistés.
        modelBuilder.Ignore<IDomainEvent>();

        ConfigureModel(modelBuilder);

        var tenantOwnedRoots = modelBuilder.Model.GetEntityTypes()
            .Where(t => t.BaseType is null && !t.IsOwned() && typeof(ITenantOwned).IsAssignableFrom(t.ClrType))
            .Select(t => t.ClrType)
            .ToList();

        foreach (var clrType in tenantOwnedRoots)
        {
            var entity = modelBuilder.Entity(clrType);
            entity.Property(nameof(ITenantOwned.TenantId)).HasColumnName("tenant_id").IsRequired();
            entity.HasIndex(nameof(ITenantOwned.TenantId));

            ApplyFilterMethod.MakeGenericMethod(clrType).Invoke(this, new object[] { modelBuilder });
        }
    }

    private void ApplyTenantFilter<TEntity>(ModelBuilder modelBuilder)
        where TEntity : class, ITenantOwned
    {
        modelBuilder.Entity<TEntity>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
    }
}
