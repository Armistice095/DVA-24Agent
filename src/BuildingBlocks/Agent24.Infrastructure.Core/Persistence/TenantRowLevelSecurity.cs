using System.Text.RegularExpressions;

namespace Agent24.Infrastructure.Core.Persistence;

/// <summary>
/// Génère le SQL d'activation de la Row-Level Security PostgreSQL pour une table portant une colonne tenant_id.
/// À appeler depuis les migrations : migrationBuilder.Sql(TenantRowLevelSecurity.Script("orders", "orders")).
/// </summary>
/// <remarks>
/// IMPORTANT : la RLS ne protège pas un superutilisateur ni un rôle BYPASSRLS. L'application doit se connecter
/// avec un rôle restreint (<see cref="AppRole"/>), distinct du rôle propriétaire qui exécute les migrations.
/// </remarks>
public static partial class TenantRowLevelSecurity
{
    /// <summary>Rôle PostgreSQL utilisé par l'application (sans droit superutilisateur, sans BYPASSRLS).</summary>
    public const string AppRole = "agent24_app";

    /// <summary>Paramètre de session portant le tenant courant.</summary>
    public const string SettingName = "app.tenant_id";

    public static string Script(string schema, string table)
    {
        var target = $"{Quote(schema)}.{Quote(table)}";
        const string predicate = "tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid";

        return string.Join(
            Environment.NewLine,
            $"ALTER TABLE {target} ENABLE ROW LEVEL SECURITY;",
            $"ALTER TABLE {target} FORCE ROW LEVEL SECURITY;",
            $"DROP POLICY IF EXISTS tenant_isolation ON {target};",
            $"CREATE POLICY tenant_isolation ON {target} AS PERMISSIVE FOR ALL USING ({predicate}) WITH CHECK ({predicate});",
            $"GRANT USAGE ON SCHEMA {Quote(schema)} TO {AppRole};",
            $"GRANT SELECT, INSERT, UPDATE, DELETE ON {target} TO {AppRole};");
    }

    /// <summary>Valide puis entoure de guillemets un identifiant destiné à être inséré dans du SQL.</summary>
    internal static string Quote(string identifier)
    {
        if (!SafeIdentifier().IsMatch(identifier))
        {
            throw new ArgumentException(
                $"Identifiant SQL non autorisé : « {identifier} » (attendu : minuscules, chiffres, underscore).",
                nameof(identifier));
        }

        return "\"" + identifier + "\"";
    }

    [GeneratedRegex("^[a-z_][a-z0-9_]*$")]
    private static partial Regex SafeIdentifier();
}
