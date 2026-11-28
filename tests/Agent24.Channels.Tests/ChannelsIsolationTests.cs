using Agent24.Application.Abstractions.Security;
using Agent24.Channels.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agent24.Channels.Tests;

/// <summary>
/// M1.1.1 : preuves d'isolation entre tenants sur la table <c>channels.channel_connections</c>, sur PostgreSQL réel,
/// avec le rôle applicatif restreint : applicativement (filtre EF) ET en contournant le filtre (RLS).
/// Chaque test utilise de nouveaux identifiants de tenant : les tests ne s'influencent pas.
/// </summary>
public class ChannelsIsolationTests(ChannelsDatabaseFixture fixture) : IClassFixture<ChannelsDatabaseFixture>
{
    private static readonly string[] ExpectedA = ["a1", "a2"];

    [Fact]
    public async Task Le_filtre_EF_ne_retourne_que_les_connexions_du_tenant_courant()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        await fixture.SeedConnectionAsync(a, "a1");
        await fixture.SeedConnectionAsync(a, "a2");
        await fixture.SeedConnectionAsync(b, "b1");

        await using var db = fixture.NewDb(a);
        var names = await db.ChannelConnections.Select(c => c.Name).OrderBy(n => n).ToListAsync();

        Assert.Equal(ExpectedA, names);
    }

    [Fact]
    public async Task La_RLS_tient_meme_quand_le_filtre_EF_est_contourne()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        await fixture.SeedConnectionAsync(a, "a1");
        await fixture.SeedConnectionAsync(a, "a2");
        await fixture.SeedConnectionAsync(b, "b1");

        await using var db = fixture.NewDb(a);
        var names = await db.ChannelConnections.IgnoreQueryFilters().Select(c => c.Name).OrderBy(n => n).ToListAsync();

        Assert.Equal(ExpectedA, names);
    }

    [Fact]
    public async Task La_RLS_tient_pour_du_SQL_brut_sans_aucun_filtre()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        await fixture.SeedConnectionAsync(a, "a1");
        await fixture.SeedConnectionAsync(a, "a2");
        await fixture.SeedConnectionAsync(b, "b1");

        await using var db = fixture.NewDb(a);
        var count = await db.Database
            .SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM channels.channel_connections WHERE tenant_id IS NOT NULL")
            .SingleAsync();

        Assert.Equal(2, count);
    }

    [Fact]
    public async Task Sans_tenant_resolu_aucune_connexion_n_est_visible()
    {
        await fixture.SeedConnectionAsync(Guid.NewGuid(), "x1");

        await using var db = fixture.NewDb(null);

        Assert.Empty(await db.ChannelConnections.ToListAsync());
        Assert.Empty(await db.ChannelConnections.IgnoreQueryFilters().ToListAsync());
    }

    [Fact]
    public async Task Ecrire_sans_tenant_resolu_est_refuse()
    {
        await using var db = fixture.NewDb(null);
        db.ChannelConnections.Add(NewConnection("orphelin"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Une_connexion_ajoutee_recoit_le_tenant_courant()
    {
        var a = Guid.NewGuid();
        var connection = NewConnection("auto");

        await using (var db = fixture.NewDb(a))
        {
            db.ChannelConnections.Add(connection);
            await db.SaveChangesAsync();
        }

        Assert.Equal(a, connection.TenantId);
    }

    [Fact]
    public async Task Modifier_la_connexion_d_un_autre_tenant_est_refuse_par_l_application()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var idOfB = await fixture.SeedConnectionAsync(b, "b1");

        var forged = ChannelConnection.Create(
            idOfB, ChannelType.WhatsAppWuzapi, "piratée", "v1:x:y", "v1:x:z", DateTime.UtcNow);

        await using var db = fixture.NewDb(a);
        db.ChannelConnections.Update(forged);

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task La_RLS_empeche_de_modifier_les_connexions_d_un_autre_tenant_en_SQL_brut()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        await fixture.SeedConnectionAsync(b, "b1");

        await using (var dbA = fixture.NewDb(a))
        {
            var affected = await dbA.Database.ExecuteSqlAsync(
                $"UPDATE channels.channel_connections SET name = 'piratée' WHERE tenant_id = {b}");
            Assert.Equal(0, affected);

            var deleted = await dbA.Database.ExecuteSqlAsync(
                $"DELETE FROM channels.channel_connections WHERE tenant_id = {b}");
            Assert.Equal(0, deleted);
        }

        await using var dbB = fixture.NewDb(b);
        Assert.Equal("b1", (await dbB.ChannelConnections.SingleAsync()).Name);
    }

    [Fact]
    public async Task La_RLS_empeche_d_inserer_une_connexion_pour_un_autre_tenant_en_SQL_brut()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var now = DateTime.UtcNow;

        await using var dbA = fixture.NewDb(a);

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => dbA.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO channels.channel_connections
                (id, tenant_id, type, name, session_state, session_state_changed_at,
                 encrypted_secrets, encrypted_webhook_secret, is_active, created_at)
            VALUES ({Guid.NewGuid()}, {b}, 1, 'intrus', 0, {now}, 'x', 'y', true, {now})
            """));

        var postgres = FindPostgresException(exception);
        Assert.NotNull(postgres);
        Assert.Equal("42501", postgres.SqlState);
    }

    [Fact]
    public async Task Une_connexion_du_pool_ne_garde_pas_le_tenant_de_son_utilisateur_precedent()
    {
        var a = Guid.NewGuid();
        await fixture.SeedConnectionAsync(a, "a1");

        await using (var dbA = fixture.NewDb(a))
        {
            Assert.Single(await dbA.ChannelConnections.ToListAsync());
        }

        // Même chaîne de connexion, donc très probablement la même connexion physique du pool.
        await using var dbNone = fixture.NewDb(null);
        var count = await dbNone.Database
            .SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM channels.channel_connections")
            .SingleAsync();

        Assert.Equal(0, count);
    }

    [Fact]
    public async Task Les_secrets_sont_stockes_chiffres_et_se_relisent()
    {
        var a = Guid.NewGuid();
        var id = await fixture.SeedConnectionAsync(a, "chiffrée", token: "jeton-ultra-secret-42");

        // État brut vu par le propriétaire : jamais le secret en clair.
        var stored = await fixture.ScalarAsync<string>(
            "SELECT encrypted_secrets FROM channels.channel_connections WHERE id = @id", ("id", id));
        Assert.DoesNotContain("jeton-ultra-secret-42", stored, StringComparison.Ordinal);
        Assert.StartsWith("v1:test-1:", stored, StringComparison.Ordinal);

        await using var db = fixture.NewDb(a);
        var connection = await db.ChannelConnections.SingleAsync(c => c.Id == id);

        Assert.Equal("jeton-ultra-secret-42", fixture.Secrets.OpenSecrets(connection)["userToken"]);
        Assert.False(string.IsNullOrEmpty(fixture.Secrets.OpenWebhookSecret(connection)));
    }

    [Fact]
    public async Task Un_secret_chiffre_recopie_vers_un_autre_tenant_est_illisible()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var idA = await fixture.SeedConnectionAsync(a, "source", token: "jeton-du-tenant-a");
        var idB = await fixture.SeedConnectionAsync(b, "cible", token: "jeton-du-tenant-b");

        // Un attaquant (ou une erreur de migration) copie le chiffré de A dans la ligne de B.
        await fixture.ExecuteAsOwnerAsync(
            """
            UPDATE channels.channel_connections
            SET encrypted_secrets = (SELECT encrypted_secrets FROM channels.channel_connections WHERE id = @a)
            WHERE id = @b
            """,
            ("a", idA),
            ("b", idB));

        await using var db = fixture.NewDb(b);
        var connection = await db.ChannelConnections.SingleAsync(c => c.Id == idB);

        Assert.Throws<SecretProtectionException>(() => fixture.Secrets.OpenSecrets(connection));
    }

    [Fact]
    public async Task L_etat_de_session_est_persiste()
    {
        var a = Guid.NewGuid();
        var id = await fixture.SeedConnectionAsync(a, "session");

        await using (var db = fixture.NewDb(a))
        {
            var connection = await db.ChannelConnections.SingleAsync(c => c.Id == id);
            connection.MarkConnected("22997000001", DateTime.UtcNow);
            await db.SaveChangesAsync();
        }

        await using var reloaded = fixture.NewDb(a);
        var loaded = await reloaded.ChannelConnections.SingleAsync(c => c.Id == id);

        Assert.Equal(ChannelSessionState.Connected, loaded.SessionState);
        Assert.Equal("22997000001", loaded.ExternalId);
        Assert.NotNull(loaded.UpdatedAt);
    }

    [Fact]
    public async Task Un_identifiant_externe_est_unique_par_tenant_et_par_type()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        await fixture.SeedConnectionAsync(a, "premier", externalId: "22997000002");

        // Même tenant, même type, même identifiant : refusé par la base.
        await Assert.ThrowsAsync<DbUpdateException>(() =>
            fixture.SeedConnectionAsync(a, "doublon", externalId: "22997000002"));

        // Autre type de canal, ou autre tenant : autorisés.
        await fixture.SeedConnectionAsync(a, "autre type", externalId: "22997000002", type: ChannelType.WhatsAppCloud);
        await fixture.SeedConnectionAsync(b, "autre tenant", externalId: "22997000002");

        // Sans identifiant (jamais couplées), plusieurs connexions peuvent coexister.
        await fixture.SeedConnectionAsync(a, "non couplée 1");
        await fixture.SeedConnectionAsync(a, "non couplée 2");
    }

    [Fact]
    public async Task Le_script_du_schema_est_rejouable_sans_toucher_aux_donnees()
    {
        var a = Guid.NewGuid();
        await fixture.SeedConnectionAsync(a, "avant rejeu");

        await Agent24.Channels.Infrastructure.Persistence.ChannelsSchema.ApplyAsync(fixture.OwnerConnectionString);

        await using var db = fixture.NewDb(a);
        Assert.Equal("avant rejeu", (await db.ChannelConnections.SingleAsync()).Name);
    }

    private static ChannelConnection NewConnection(string name) =>
        ChannelConnection.Create(Guid.NewGuid(), ChannelType.WhatsAppWuzapi, name, "v1:x:y", "v1:x:z", DateTime.UtcNow);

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
