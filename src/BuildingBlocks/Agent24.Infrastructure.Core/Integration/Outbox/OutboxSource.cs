using Agent24.Infrastructure.Core.Persistence;

namespace Agent24.Infrastructure.Core.Integration.Outbox;

/// <summary>Schéma dont l'outbox est relayée.</summary>
public sealed record OutboxSource
{
    public OutboxSource(string schema)
    {
        // Valide l'identifiant dès l'enregistrement : il est ensuite inséré dans le SQL du relais.
        QuotedSchema = TenantRowLevelSecurity.Quote(schema);
        Schema = schema;
    }

    public string Schema { get; }

    internal string QuotedSchema { get; }
}
