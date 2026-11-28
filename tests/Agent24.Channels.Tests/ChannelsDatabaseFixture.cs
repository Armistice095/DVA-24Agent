using Agent24.Channels.Application.Security;
using Agent24.Channels.Domain;
using Agent24.Channels.Infrastructure.Persistence;
using Agent24.Infrastructure.Core.Integration;
using Agent24.Infrastructure.Core.Integration.Outbox;
using Agent24.Infrastructure.Core.Persistence;
using Agent24.Infrastructure.Core.Tenancy;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agent24.Channels.Tests;

/// <summary>
/// Base PostgreSQL jetable avec le VRAI schéma « channels » (script de production, RLS, outbox et inbox).
/// L'application s'y connecte avec le rôle restreint agent24_app, comme en production : un superutilisateur
/// contournerait la RLS et fausserait la preuve.
/// </summary>
public sealed class ChannelsDatabaseFixture : IAsyncLifetime
{
    private const string AppPassword = "agent24_app_dev_password";
    private const string RelayPassword = "agent24_relay_dev_password";

    private static readonly string AdminConnectionString =
        Environment.GetEnvironmentVariable("AGENT24_TEST_ADMIN_CONNECTION")
        ?? "Host=localhost;Port=5432;Username=agent24;Password=agent24_dev_password;Database=postgres";

    private readonly string _databaseName = $"agent24_test_{Guid.NewGuid():N}";

    public ChannelSecretsService Secrets { get; } = new(TestSecretProtection.Create());

    public string AppConnectionString { get; private set; } = string.Empty;

    /// <summary>Connexion propriétaire à la base de test : pour VÉRIFIER l'état brut ou simuler une corruption, jamais pour agir.</summary>
    public string OwnerConnectionString { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        try
        {
            await using var admin = new NpgsqlConnection(AdminConnectionString);
            await admin.OpenAsync();

            await Execute(admin, CreateRole(TenantRowLevelSecurity.AppRole, AppPassword));
            await Execute(admin, CreateRole(MessagingSchema.RelayRole, RelayPassword));
            await Execute(admin, $"CREATE DATABASE \"{_databaseName}\"");
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "PostgreSQL est inaccessible. Lancer l'infrastructure (cd deploy/dev puis docker compose up -d) " +
                "ou définir AGENT24_TEST_ADMIN_CONNECTION. Détail : " + ex.Message, ex);
        }

        OwnerConnectionString = new NpgsqlConnectionStringBuilder(AdminConnectionString)
        {
            Database = _databaseName,
        }.ConnectionString;

        // Le script de production, tel quel.
        await ChannelsSchema.ApplyAsync(OwnerConnectionString);

        AppConnectionString = new NpgsqlConnectionStringBuilder(OwnerConnectionString)
        {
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

    /// <summary>Un contexte comme celui d'une requête : pour un tenant donné, ou sans tenant résolu.</summary>
    public ChannelsDbContext NewDb(Guid? tenantId)
    {
        var tenant = new TenantContext();
        if (tenantId is { } id)
        {
            tenant.SetTenant(id);
        }

        var options = new DbContextOptionsBuilder<ChannelsDbContext>()
            .UseNpgsql(AppConnectionString)
            .AddInterceptors(new TenantConnectionInterceptor(tenant), new TenantSaveChangesInterceptor(tenant))
            .Options;

        return new ChannelsDbContext(options, tenant, new MessageContext());
    }

    /// <summary>Crée une connexion chiffrée pour le tenant et la sauvegarde ; renvoie son identifiant.</summary>
    public async Task<Guid> SeedConnectionAsync(
        Guid tenantId,
        string name,
        string? externalId = null,
        ChannelType type = ChannelType.WhatsAppWuzapi,
        string token = "jeton-de-test")
    {
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;

        var connection = ChannelConnection.Create(
            id,
            type,
            name,
            Secrets.SealSecrets(tenantId, id, new Dictionary<string, string> { ["userToken"] = token }),
            Secrets.SealWebhookSecret(tenantId, id, ChannelSecretsService.GenerateWebhookSecret()),
            now);

        if (externalId is not null)
        {
            connection.MarkConnected(externalId, now);
        }

        await using var db = NewDb(tenantId);
        db.ChannelConnections.Add(connection);
        await db.SaveChangesAsync();

        return id;
    }

    /// <summary>Lit une valeur scalaire avec la connexion propriétaire (vérification brute de la base).</summary>
    public async Task<T> ScalarAsync<T>(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(OwnerConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return (T)(await command.ExecuteScalarAsync())!;
    }

    /// <summary>Exécute une commande avec la connexion propriétaire (simule une corruption ou une copie malveillante).</summary>
    public async Task ExecuteAsOwnerAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(OwnerConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await command.ExecuteNonQueryAsync();
    }

    private static string CreateRole(string role, string password) =>
        string.Join(
            " ",
            "DO $$ BEGIN",
            $"IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = '{role}') THEN",
            $"CREATE ROLE {role} LOGIN PASSWORD '{password}' NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS;",
            // Un autre projet de test peut créer le même rôle au même instant.
            "END IF; EXCEPTION WHEN duplicate_object OR unique_violation THEN NULL; END $$;");

    private static async Task Execute(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
