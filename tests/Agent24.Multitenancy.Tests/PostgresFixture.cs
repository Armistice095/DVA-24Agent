using Agent24.Infrastructure.Core.Persistence;
using Agent24.Infrastructure.Core.Tenancy;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agent24.Multitenancy.Tests;

/// <summary>
/// Crée une base PostgreSQL jetable (une par classe de test) sur le serveur du docker-compose de dev,
/// y installe une table protégée par la RLS, puis la supprime à la fin.
/// Les tests se connectent avec le rôle restreint agent24_app, comme l'application : un superutilisateur
/// contournerait la RLS et fausserait la preuve.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private const string AppPassword = "agent24_app_dev_password";

    private static readonly string AdminConnectionString =
        Environment.GetEnvironmentVariable("AGENT24_TEST_ADMIN_CONNECTION")
        ?? "Host=localhost;Port=5432;Username=agent24;Password=agent24_dev_password;Database=postgres";

    private readonly string _databaseName = $"agent24_test_{Guid.NewGuid():N}";
    private string _appConnectionString = string.Empty;

    public async Task InitializeAsync()
    {
        try
        {
            await using var admin = new NpgsqlConnection(AdminConnectionString);
            await admin.OpenAsync();

            await Execute(admin, string.Join(
                " ",
                "DO $$ BEGIN",
                $"IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = '{TenantRowLevelSecurity.AppRole}') THEN",
                $"CREATE ROLE {TenantRowLevelSecurity.AppRole} LOGIN PASSWORD '{AppPassword}'",
                "NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS;",
                // Un autre projet de test peut créer le même rôle au même instant.
                "END IF; EXCEPTION WHEN duplicate_object OR unique_violation THEN NULL; END $$;"));
            await Execute(admin, $"CREATE DATABASE \"{_databaseName}\"");
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "PostgreSQL est inaccessible. Lancer l'infrastructure (cd deploy/dev puis docker compose up -d) " +
                "ou définir AGENT24_TEST_ADMIN_CONNECTION. Détail : " + ex.Message, ex);
        }

        var adminBuilder = new NpgsqlConnectionStringBuilder(AdminConnectionString) { Database = _databaseName };
        await using (var db = new NpgsqlConnection(adminBuilder.ConnectionString))
        {
            await db.OpenAsync();
            await Execute(db, "CREATE SCHEMA test");
            await Execute(db, "CREATE TABLE test.widgets (id uuid PRIMARY KEY, tenant_id uuid NOT NULL, name text NOT NULL)");
            await Execute(db, TenantRowLevelSecurity.Script("test", "widgets"));
        }

        _appConnectionString = new NpgsqlConnectionStringBuilder(AdminConnectionString)
        {
            Database = _databaseName,
            Username = TenantRowLevelSecurity.AppRole,
            Password = AppPassword,
        }.ConnectionString;
    }

    public async Task DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();

        await using var admin = new NpgsqlConnection(AdminConnectionString);
        await admin.OpenAsync();
        await Execute(admin, $"DROP DATABASE IF EXISTS \"{_databaseName}\" WITH (FORCE)");
    }

    /// <summary>Crée un contexte comme le ferait l'application, pour un tenant donné (ou aucun).</summary>
    public TestDbContext CreateContext(Guid? tenantId)
    {
        var tenant = new TenantContext();
        if (tenantId is { } id)
        {
            tenant.SetTenant(id);
        }

        var options = new DbContextOptionsBuilder<TestDbContext>()
            .UseNpgsql(_appConnectionString)
            .AddInterceptors(new TenantConnectionInterceptor(tenant), new TenantSaveChangesInterceptor(tenant))
            .Options;

        return new TestDbContext(options, tenant);
    }

    public async Task SeedAsync(Guid tenantId, params string[] names)
    {
        await using var context = CreateContext(tenantId);
        foreach (var name in names)
        {
            context.Widgets.Add(new Widget(name));
        }

        await context.SaveChangesAsync();
    }

    private static async Task Execute(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
