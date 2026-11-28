using Agent24.Infrastructure.Core.Integration.Outbox;
using Agent24.Infrastructure.Core.Persistence;
using Npgsql;

namespace Agent24.Tenancy.Infrastructure.Persistence;

/// <summary>
/// SQL du schéma « tenancy » : tables, Row-Level Security, outbox/inbox et fonctions de résolution du tenant.
/// Le script est rejouable (IF NOT EXISTS, CREATE OR REPLACE) et s'exécute avec le rôle propriétaire,
/// jamais avec le rôle applicatif : <c>dotnet run --project src/Hosts/Agent24.Api -- db:migrate</c>.
/// </summary>
/// <remarks>
/// Problème résolu ici : au login, le tenant n'est pas encore connu, or la RLS (échec fermé) ne montre rien
/// sans tenant. Plutôt que de donner à l'application un rôle qui contourne la RLS, trois fonctions
/// SECURITY DEFINER, détenues par le rôle <see cref="AuthRole"/> (sans LOGIN, sans BYPASSRLS), ne renvoient
/// que l'identifiant du tenant à partir d'une clé de recherche (e-mail ou hash de jeton). Une fois le tenant
/// connu, toutes les lectures suivantes passent par la RLS normale. Le rôle applicatif ne lit toujours
/// jamais une ligne d'un autre tenant, ni un hash de mot de passe.
/// L'e-mail est unique sur toute la plateforme (un utilisateur appartient à un seul tenant, décision D-028).
/// </remarks>
public static class TenancySchema
{
    public const string Schema = "tenancy";

    /// <summary>Rôle (sans connexion) qui détient les fonctions de résolution et n'a qu'un accès SELECT par colonnes.</summary>
    public const string AuthRole = "agent24_auth";

    public const string ResolveLoginTenantFunction = "resolve_login_tenant";
    public const string ResolveRefreshTenantFunction = "resolve_refresh_tenant";
    public const string ResolveResetTenantFunction = "resolve_reset_tenant";

    private static readonly string[] TenantTables =
    [
        "tenants",
        "tenant_users",
        "user_credentials",
        "refresh_tokens",
        "password_reset_tokens",
    ];

    public static string Script()
    {
        var statements = new List<string>
        {
            $"CREATE SCHEMA IF NOT EXISTS {Schema};",
            CreateAuthRole(),

            string.Join(
                ' ',
                $"CREATE TABLE IF NOT EXISTS {Schema}.tenants (",
                "id uuid PRIMARY KEY, tenant_id uuid NOT NULL,",
                "name varchar(200) NOT NULL, trade_name varchar(200) NULL, email varchar(200) NULL,",
                "is_active boolean NOT NULL, created_at timestamptz NOT NULL);"),

            string.Join(
                ' ',
                $"CREATE TABLE IF NOT EXISTS {Schema}.tenant_users (",
                "id uuid PRIMARY KEY, tenant_id uuid NOT NULL,",
                "email varchar(200) NOT NULL, role integer NOT NULL,",
                "is_active boolean NOT NULL, created_at timestamptz NOT NULL);"),
            $"CREATE UNIQUE INDEX IF NOT EXISTS ux_tenant_users_email ON {Schema}.tenant_users (email);",

            string.Join(
                ' ',
                $"CREATE TABLE IF NOT EXISTS {Schema}.user_credentials (",
                "id uuid PRIMARY KEY, tenant_id uuid NOT NULL,",
                $"tenant_user_id uuid NOT NULL REFERENCES {Schema}.tenant_users (id) ON DELETE CASCADE,",
                "password_hash varchar(500) NOT NULL, created_at timestamptz NOT NULL, updated_at timestamptz NULL);"),
            $"CREATE UNIQUE INDEX IF NOT EXISTS ux_user_credentials_user ON {Schema}.user_credentials (tenant_user_id);",

            string.Join(
                ' ',
                $"CREATE TABLE IF NOT EXISTS {Schema}.refresh_tokens (",
                "id uuid PRIMARY KEY, tenant_id uuid NOT NULL,",
                $"tenant_user_id uuid NOT NULL REFERENCES {Schema}.tenant_users (id) ON DELETE CASCADE,",
                "token_hash varchar(64) NOT NULL, expires_at timestamptz NOT NULL,",
                "revoked_at timestamptz NULL, replaced_by_token_hash varchar(64) NULL);"),
            $"CREATE UNIQUE INDEX IF NOT EXISTS ux_refresh_tokens_hash ON {Schema}.refresh_tokens (token_hash);",
            $"CREATE INDEX IF NOT EXISTS ix_refresh_tokens_user ON {Schema}.refresh_tokens (tenant_user_id, revoked_at);",

            string.Join(
                ' ',
                $"CREATE TABLE IF NOT EXISTS {Schema}.password_reset_tokens (",
                "id uuid PRIMARY KEY, tenant_id uuid NOT NULL,",
                $"tenant_user_id uuid NOT NULL REFERENCES {Schema}.tenant_users (id) ON DELETE CASCADE,",
                "token_hash varchar(64) NOT NULL, expires_at timestamptz NOT NULL, used_at timestamptz NULL);"),
            $"CREATE UNIQUE INDEX IF NOT EXISTS ux_password_reset_tokens_hash ON {Schema}.password_reset_tokens (token_hash);",
            $"CREATE INDEX IF NOT EXISTS ix_password_reset_tokens_user ON {Schema}.password_reset_tokens (tenant_user_id, used_at);",
        };

        foreach (var table in TenantTables)
        {
            statements.Add($"CREATE INDEX IF NOT EXISTS ix_{table}_tenant_id ON {Schema}.{table} (tenant_id);");
            statements.Add(TenantRowLevelSecurity.Script(Schema, table));
        }

        statements.Add(MessagingSchema.Script(Schema));
        statements.AddRange(AuthLookupStatements());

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

    private static string CreateAuthRole() =>
        string.Join(
            ' ',
            "DO $$ BEGIN",
            $"IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = '{AuthRole}') THEN",
            $"CREATE ROLE {AuthRole} NOLOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS;",
            // Un autre script ou projet de test peut créer le même rôle au même instant.
            "END IF; EXCEPTION WHEN duplicate_object OR unique_violation THEN NULL; END $$;");

    private static IEnumerable<string> AuthLookupStatements()
    {
        // PostgreSQL exige que le futur propriétaire d'une fonction ait CREATE sur le schéma : droit accordé le temps
        // du transfert de propriété, puis retiré (ce rôle n'a pas de LOGIN, mais le moindre privilège reste la règle).
        yield return $"GRANT USAGE, CREATE ON SCHEMA {Schema} TO {AuthRole};";

        // Accès par colonnes : le rôle de résolution ne peut lire ni hash de mot de passe, ni jeton en clair.
        yield return $"GRANT SELECT (tenant_id, email, is_active) ON {Schema}.tenant_users TO {AuthRole};";
        yield return $"GRANT SELECT (tenant_id, token_hash) ON {Schema}.refresh_tokens TO {AuthRole};";
        yield return $"GRANT SELECT (tenant_id, token_hash) ON {Schema}.password_reset_tokens TO {AuthRole};";

        foreach (var statement in LookupFunction(ResolveLoginTenantFunction, "tenant_users", "email = lower(p_key) AND is_active"))
        {
            yield return statement;
        }

        foreach (var statement in LookupFunction(ResolveRefreshTenantFunction, "refresh_tokens", "token_hash = p_key"))
        {
            yield return statement;
        }

        foreach (var statement in LookupFunction(ResolveResetTenantFunction, "password_reset_tokens", "token_hash = p_key"))
        {
            yield return statement;
        }

        yield return $"REVOKE CREATE ON SCHEMA {Schema} FROM {AuthRole};";
    }

    private static IEnumerable<string> LookupFunction(string function, string table, string condition)
    {
        var qualified = $"{Schema}.{function}";

        yield return $"DROP POLICY IF EXISTS auth_lookup ON {Schema}.{table};";
        yield return $"CREATE POLICY auth_lookup ON {Schema}.{table} FOR SELECT TO {AuthRole} USING (true);";

        yield return string.Join(
            ' ',
            $"CREATE OR REPLACE FUNCTION {qualified}(p_key text) RETURNS SETOF uuid",
            "LANGUAGE sql STABLE SECURITY DEFINER SET search_path = pg_catalog, pg_temp",
            $"AS $$ SELECT tenant_id FROM {Schema}.{table} WHERE {condition} LIMIT 1 $$;");

        yield return $"ALTER FUNCTION {qualified}(text) OWNER TO {AuthRole};";
        yield return $"REVOKE ALL ON FUNCTION {qualified}(text) FROM PUBLIC;";
        yield return $"GRANT EXECUTE ON FUNCTION {qualified}(text) TO {TenantRowLevelSecurity.AppRole};";
    }
}
