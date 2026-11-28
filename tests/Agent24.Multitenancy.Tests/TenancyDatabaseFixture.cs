using Agent24.Infrastructure.Core.Auth;
using Agent24.Infrastructure.Core.Integration;
using Agent24.Infrastructure.Core.Persistence;
using Agent24.Infrastructure.Core.Tenancy;
using Agent24.Tenancy.Application.Auth;
using Agent24.Tenancy.Infrastructure.Auth;
using Agent24.Tenancy.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Agent24.Multitenancy.Tests;

/// <summary>
/// Base PostgreSQL jetable avec le VRAI schéma « tenancy » (script de production, RLS, fonctions de résolution).
/// L'application s'y connecte avec le rôle restreint agent24_app, comme en production : un superutilisateur
/// contournerait la RLS et fausserait la preuve.
/// </summary>
public sealed class TenancyDatabaseFixture : IAsyncLifetime
{
    private const string AppPassword = "agent24_app_dev_password";
    private const string RelayPassword = "agent24_relay_dev_password";

    private static readonly string AdminConnectionString =
        Environment.GetEnvironmentVariable("AGENT24_TEST_ADMIN_CONNECTION")
        ?? "Host=localhost;Port=5432;Username=agent24;Password=agent24_dev_password;Database=postgres";

    private readonly string _databaseName = $"agent24_test_{Guid.NewGuid():N}";

    public static JwtOptions Jwt { get; } = new()
    {
        Key = "cle-de-test-uniquement-0123456789-abcdefghij",
    };

    public string AppConnectionString { get; private set; } = string.Empty;

    /// <summary>Connexion propriétaire à la base de test : pour VÉRIFIER l'état brut (hash, révocation), jamais pour agir.</summary>
    public string OwnerConnectionString { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        try
        {
            await using var admin = new NpgsqlConnection(AdminConnectionString);
            await admin.OpenAsync();

            await Execute(admin, CreateRole(TenantRowLevelSecurity.AppRole, AppPassword));
            await Execute(admin, CreateRole(Agent24.Infrastructure.Core.Integration.Outbox.MessagingSchema.RelayRole, RelayPassword));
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
        await TenancySchema.ApplyAsync(OwnerConnectionString);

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

    /// <summary>Une portée comme celle d'une requête HTTP : tenant vide au départ, nouveau contexte EF.</summary>
    public TenancyScope NewScope(IPasswordResetNotifier? notifier = null, ITimeProvider? time = null)
    {
        var tenant = new TenantContext();
        var options = new DbContextOptionsBuilder<TenancyDbContext>()
            .UseNpgsql(AppConnectionString)
            .AddInterceptors(new TenantConnectionInterceptor(tenant), new TenantSaveChangesInterceptor(tenant))
            .Options;

        var db = new TenancyDbContext(options, tenant, new MessageContext());
        var auth = new AuthService(
            db,
            tenant,
            Options.Create(Jwt),
            time ?? new SystemTimeProvider(),
            notifier ?? new CapturingNotifier(),
            NullLogger<AuthService>.Instance);

        return new TenancyScope(auth, tenant, db);
    }

    /// <summary>Crée un tenant et son Owner (mot de passe <see cref="TestData.Password"/>), avec un e-mail unique.</summary>
    public async Task<(Guid TenantId, string Email)> SeedTenantAsync(string label)
    {
        var email = $"{label}-{Guid.NewGuid():N}@test.local".ToLowerInvariant();
        var result = await TenancySeeder.SeedAsync(AppConnectionString, $"Tenant {label}", email, TestData.Password);
        return (result.TenantId, email);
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

public static class TestData
{
    public const string Password = "Correct-Horse-42";
}

/// <summary>Portée de test : service d'authentification, contexte de tenant et contexte EF d'une même « requête ».</summary>
public sealed class TenancyScope(AuthService auth, TenantContext tenant, TenancyDbContext db) : IAsyncDisposable
{
    public AuthService Auth { get; } = auth;

    public TenantContext Tenant { get; } = tenant;

    public TenancyDbContext Db { get; } = db;

    public ValueTask DisposeAsync() => Db.DisposeAsync();
}

/// <summary>Remplace l'envoi d'e-mail : garde les jetons « envoyés » pour que les tests les utilisent.</summary>
public sealed class CapturingNotifier : IPasswordResetNotifier
{
    public List<(string Email, string Token)> Sent { get; } = [];

    public Task NotifyAsync(string email, string resetToken, DateTime expiresAt, CancellationToken cancellationToken = default)
    {
        Sent.Add((email, resetToken));
        return Task.CompletedTask;
    }
}

/// <summary>Horloge figée pour tester l'expiration sans attendre.</summary>
public sealed class FixedTimeProvider(DateTime utcNow) : ITimeProvider
{
    public DateTime UtcNow { get; } = utcNow;
}
