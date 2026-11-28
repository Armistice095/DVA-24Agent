using Agent24.Infrastructure.Core.Integration.Outbox;
using Agent24.Infrastructure.Core.Persistence;
using Npgsql;

namespace Agent24.Channels.Infrastructure.Persistence;

/// <summary>
/// SQL du schéma « channels » : tables, Row-Level Security, outbox et inbox du module.
/// Comme <c>TenancySchema</c> (décision D-029), le script est rejouable (IF NOT EXISTS) et s'exécute avec le rôle
/// propriétaire, jamais avec le rôle applicatif : <c>dotnet run --project src/Hosts/Agent24.Api -- db:migrate</c>.
/// Il suppose que les rôles <c>agent24_app</c> et <c>agent24_relay</c> existent (<c>deploy/dev/initdb/01-roles.sql</c>).
/// </summary>
/// <remarks>
/// Les secrets ne sont stockés que chiffrés (<c>encrypted_secrets</c>, <c>encrypted_webhook_secret</c>), jamais en clair.
/// Pour modifier une table, ajouter un <c>ALTER TABLE ... ADD COLUMN IF NOT EXISTS</c> à la suite de la création :
/// le script doit rester rejouable sur une base existante.
/// </remarks>
public static class ChannelsSchema
{
    public const string Schema = "channels";

    private static readonly string[] TenantTables =
    [
        "channel_connections",
    ];

    public static string Script()
    {
        var statements = new List<string>
        {
            $"CREATE SCHEMA IF NOT EXISTS {Schema};",

            $"""
            CREATE TABLE IF NOT EXISTS {Schema}.channel_connections (
                id                       uuid         PRIMARY KEY,
                tenant_id                uuid         NOT NULL,
                type                     integer      NOT NULL,
                name                     varchar(200) NOT NULL,
                external_id              varchar(200) NULL,
                session_state            integer      NOT NULL,
                session_state_changed_at timestamptz  NOT NULL,
                encrypted_secrets        text         NOT NULL,
                encrypted_webhook_secret text         NOT NULL,
                is_active                boolean      NOT NULL,
                created_at               timestamptz  NOT NULL,
                updated_at               timestamptz  NULL
            );
            """,

            // Commence par tenant_id : sert aussi aux recherches par tenant.
            $"CREATE UNIQUE INDEX IF NOT EXISTS ux_channel_connections_external ON {Schema}.channel_connections (tenant_id, type, external_id) WHERE external_id IS NOT NULL;",
        };

        foreach (var table in TenantTables)
        {
            statements.Add(TenantRowLevelSecurity.Script(Schema, table));
        }

        statements.Add(MessagingSchema.Script(Schema));

        return string.Join(Environment.NewLine, statements);
    }

    /// <summary>Applique le script avec une connexion propriétaire (jamais le rôle applicatif).</summary>
    public static async Task ApplyAsync(string ownerConnectionString, CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(ownerConnectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new NpgsqlCommand(Script(), connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
