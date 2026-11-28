using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agent24.Multitenancy.Tests;

/// <summary>
/// Preuves d'isolation entre tenants, sur PostgreSQL réel, avec le rôle applicatif restreint.
/// Chaque test utilise de nouveaux identifiants de tenant : les tests ne s'influencent pas.
/// </summary>
public class TenantIsolationTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    private static readonly string[] ExpectedA = ["a1", "a2"];

    [Fact]
    public async Task Le_filtre_EF_ne_retourne_que_les_lignes_du_tenant_courant()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        await fixture.SeedAsync(a, "a1", "a2");
        await fixture.SeedAsync(b, "b1");

        await using var context = fixture.CreateContext(a);
        var names = await context.Widgets.Select(w => w.Name).OrderBy(n => n).ToListAsync();

        Assert.Equal(ExpectedA, names);
    }

    [Fact]
    public async Task La_RLS_tient_meme_quand_le_filtre_EF_est_contourne()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        await fixture.SeedAsync(a, "a1", "a2");
        await fixture.SeedAsync(b, "b1");

        await using var context = fixture.CreateContext(a);
        var names = await context.Widgets.IgnoreQueryFilters().Select(w => w.Name).OrderBy(n => n).ToListAsync();

        Assert.Equal(ExpectedA, names);
    }

    [Fact]
    public async Task La_RLS_tient_pour_du_SQL_brut_sans_aucun_filtre()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        await fixture.SeedAsync(a, "a1", "a2");
        await fixture.SeedAsync(b, "b1");

        await using var context = fixture.CreateContext(a);
        var count = await context.Database
            .SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM test.widgets WHERE tenant_id IS NOT NULL")
            .SingleAsync();

        Assert.Equal(2, count);
    }

    [Fact]
    public async Task Sans_tenant_resolu_aucune_ligne_n_est_visible()
    {
        await fixture.SeedAsync(Guid.NewGuid(), "x1");

        await using var context = fixture.CreateContext(null);

        Assert.Empty(await context.Widgets.ToListAsync());
        Assert.Empty(await context.Widgets.IgnoreQueryFilters().ToListAsync());
    }

    [Fact]
    public async Task Ecrire_sans_tenant_resolu_est_refuse()
    {
        await using var context = fixture.CreateContext(null);
        context.Widgets.Add(new Widget("orphelin"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task Une_entite_ajoutee_recoit_le_tenant_courant()
    {
        var a = Guid.NewGuid();
        var widget = new Widget("auto");

        await using (var context = fixture.CreateContext(a))
        {
            context.Widgets.Add(widget);
            await context.SaveChangesAsync();
        }

        Assert.Equal(a, widget.TenantId);
    }

    [Fact]
    public async Task Modifier_une_entite_d_un_autre_tenant_est_refuse_par_l_application()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        await fixture.SeedAsync(b, "b1");

        Guid idOfB;
        await using (var contextB = fixture.CreateContext(b))
        {
            idOfB = (await contextB.Widgets.SingleAsync()).Id;
        }

        await using var contextA = fixture.CreateContext(a);
        contextA.Widgets.Update(new Widget(idOfB, "piraté"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => contextA.SaveChangesAsync());
    }

    [Fact]
    public async Task La_RLS_empeche_de_modifier_les_lignes_d_un_autre_tenant_en_SQL_brut()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        await fixture.SeedAsync(b, "b1");

        await using (var contextA = fixture.CreateContext(a))
        {
            var affected = await contextA.Database.ExecuteSqlAsync(
                $"UPDATE test.widgets SET name = 'piraté' WHERE tenant_id = {b}");
            Assert.Equal(0, affected);
        }

        await using var contextB = fixture.CreateContext(b);
        Assert.Equal("b1", (await contextB.Widgets.SingleAsync()).Name);
    }

    [Fact]
    public async Task La_RLS_empeche_d_inserer_une_ligne_pour_un_autre_tenant_en_SQL_brut()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();

        await using var contextA = fixture.CreateContext(a);

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => contextA.Database.ExecuteSqlAsync(
            $"INSERT INTO test.widgets (id, tenant_id, name) VALUES ({Guid.NewGuid()}, {b}, 'intrus')"));

        var postgres = FindPostgresException(exception);
        Assert.NotNull(postgres);
        Assert.Equal("42501", postgres.SqlState);
    }

    [Fact]
    public async Task Une_connexion_du_pool_ne_garde_pas_le_tenant_de_son_utilisateur_precedent()
    {
        var a = Guid.NewGuid();
        await fixture.SeedAsync(a, "a1");

        await using (var contextA = fixture.CreateContext(a))
        {
            Assert.Single(await contextA.Widgets.ToListAsync());
        }

        // Même chaîne de connexion, donc très probablement la même connexion physique du pool.
        await using var contextNone = fixture.CreateContext(null);
        var count = await contextNone.Database
            .SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM test.widgets")
            .SingleAsync();

        Assert.Equal(0, count);
    }

    private static PostgresException? FindPostgresException(Exception? exception)
    {
        while (exception is not null)
        {
            if (exception is PostgresException postgres)
            {
                return postgres;
            }

            exception = exception.InnerException;
        }

        return null;
    }
}
