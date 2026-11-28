using Microsoft.EntityFrameworkCore;

namespace Agent24.Tenancy.Infrastructure.Persistence;

/// <summary>
/// Retrouve le tenant d'une clé (e-mail, hash de jeton) AVANT que le tenant soit connu, par les fonctions
/// SECURITY DEFINER de <see cref="TenancySchema"/>. Ne renvoie qu'un identifiant de tenant, rien d'autre.
/// À appeler avant de fixer le tenant : la connexion ouverte ici porte un tenant vide, puis est rendue au pool.
/// </summary>
internal static class AuthLookup
{
    public static Task<Guid?> ResolveLoginTenantAsync(TenancyDbContext db, string normalizedEmail, CancellationToken cancellationToken) =>
        FirstOrNullAsync(
            db.Database.SqlQuery<Guid>($"""SELECT t.v AS "Value" FROM tenancy.resolve_login_tenant({normalizedEmail}) AS t(v)"""),
            cancellationToken);

    public static Task<Guid?> ResolveRefreshTenantAsync(TenancyDbContext db, string tokenHash, CancellationToken cancellationToken) =>
        FirstOrNullAsync(
            db.Database.SqlQuery<Guid>($"""SELECT t.v AS "Value" FROM tenancy.resolve_refresh_tenant({tokenHash}) AS t(v)"""),
            cancellationToken);

    public static Task<Guid?> ResolveResetTenantAsync(TenancyDbContext db, string tokenHash, CancellationToken cancellationToken) =>
        FirstOrNullAsync(
            db.Database.SqlQuery<Guid>($"""SELECT t.v AS "Value" FROM tenancy.resolve_reset_tenant({tokenHash}) AS t(v)"""),
            cancellationToken);

    private static async Task<Guid?> FirstOrNullAsync(IQueryable<Guid> query, CancellationToken cancellationToken)
    {
        var rows = await query.ToListAsync(cancellationToken);
        return rows.Count == 0 ? null : rows[0];
    }
}
