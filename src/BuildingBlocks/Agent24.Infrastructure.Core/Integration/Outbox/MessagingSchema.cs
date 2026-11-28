using Agent24.Infrastructure.Core.Persistence;

namespace Agent24.Infrastructure.Core.Integration.Outbox;

/// <summary>
/// SQL des tables outbox et inbox d'un module. À appeler depuis ses migrations :
/// migrationBuilder.Sql(MessagingSchema.Script("orders")). Le script est rejouable.
/// </summary>
/// <remarks>
/// Moindre privilège : l'application (agent24_app) ne peut qu'insérer et lire les lignes de son tenant,
/// la RLS garantit donc qu'un message porte bien le tenant de celui qui l'a écrit. Le relais
/// (agent24_relay) voit tous les tenants, mais uniquement sur ces deux tables.
/// </remarks>
public static class MessagingSchema
{
    /// <summary>Rôle PostgreSQL du relais et de la purge.</summary>
    public const string RelayRole = "agent24_relay";

    public static string Script(string schema)
    {
        var s = TenantRowLevelSecurity.Quote(schema);
        var outbox = $"{s}.outbox_messages";
        var inbox = $"{s}.inbox_messages";
        const string app = TenantRowLevelSecurity.AppRole;
        const string predicate = "tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid";

        var statements = new List<string>
        {
            $"CREATE SCHEMA IF NOT EXISTS {s};",
            $"""
            CREATE TABLE IF NOT EXISTS {outbox} (
                id              uuid        PRIMARY KEY,
                sequence        bigint      GENERATED ALWAYS AS IDENTITY,
                tenant_id       uuid        NOT NULL,
                type            text        NOT NULL,
                payload         jsonb       NOT NULL,
                occurred_on     timestamptz NOT NULL,
                correlation_id  text        NOT NULL,
                trace_parent    text        NULL,
                attempts        integer     NOT NULL DEFAULT 0,
                next_attempt_at timestamptz NOT NULL DEFAULT now(),
                processed_at    timestamptz NULL,
                last_error      text        NULL
            );
            """,
            $"CREATE INDEX IF NOT EXISTS ix_outbox_pending ON {outbox} (sequence) WHERE processed_at IS NULL;",
            $"CREATE INDEX IF NOT EXISTS ix_outbox_processed ON {outbox} (processed_at) WHERE processed_at IS NOT NULL;",
            $"""
            CREATE TABLE IF NOT EXISTS {inbox} (
                consumer     text        NOT NULL,
                message_id   uuid        NOT NULL,
                tenant_id    uuid        NOT NULL,
                processed_at timestamptz NOT NULL DEFAULT now(),
                PRIMARY KEY (consumer, message_id)
            );
            """,
            $"CREATE INDEX IF NOT EXISTS ix_inbox_processed ON {inbox} (processed_at);",
            $"GRANT USAGE ON SCHEMA {s} TO {app}, {RelayRole};",
        };

        foreach (var table in new[] { outbox, inbox })
        {
            statements.Add($"ALTER TABLE {table} ENABLE ROW LEVEL SECURITY;");
            statements.Add($"ALTER TABLE {table} FORCE ROW LEVEL SECURITY;");
            statements.Add($"DROP POLICY IF EXISTS tenant_isolation ON {table};");
            statements.Add($"CREATE POLICY tenant_isolation ON {table} FOR ALL TO {app} USING ({predicate}) WITH CHECK ({predicate});");
            statements.Add($"DROP POLICY IF EXISTS relay_access ON {table};");
            statements.Add($"CREATE POLICY relay_access ON {table} FOR ALL TO {RelayRole} USING (true) WITH CHECK (true);");
            // Retire d'éventuels droits par défaut avant d'accorder le strict nécessaire.
            statements.Add($"REVOKE ALL ON {table} FROM {app}, {RelayRole};");
            statements.Add($"GRANT SELECT, INSERT ON {table} TO {app};");
        }

        statements.Add($"GRANT SELECT, UPDATE, DELETE ON {outbox} TO {RelayRole};");
        statements.Add($"GRANT SELECT, DELETE ON {inbox} TO {RelayRole};");

        return string.Join(Environment.NewLine, statements);
    }
}
