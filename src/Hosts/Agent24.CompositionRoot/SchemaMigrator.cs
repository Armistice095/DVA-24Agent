using Agent24.Channels.Infrastructure.Persistence;
using Agent24.Tenancy.Infrastructure.Persistence;

namespace Agent24.CompositionRoot;

/// <summary>
/// Applique les schémas PostgreSQL de tous les modules (commande <c>db:migrate</c>). Chaque script est rejouable
/// et s'exécute avec le rôle propriétaire. Un nouveau module ajoute ici son propre schéma.
/// </summary>
public static class SchemaMigrator
{
    public static async Task ApplyAllAsync(string ownerConnectionString, CancellationToken cancellationToken = default)
    {
        await TenancySchema.ApplyAsync(ownerConnectionString, cancellationToken);
        await ChannelsSchema.ApplyAsync(ownerConnectionString, cancellationToken);
    }
}
