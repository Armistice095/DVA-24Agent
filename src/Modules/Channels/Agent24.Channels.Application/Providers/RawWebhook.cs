namespace Agent24.Channels.Application.Providers;

/// <summary>
/// Requête de webhook telle que reçue : corps brut, en-têtes et paramètres d'URL, sans aucune interprétation.
/// Indépendante d'ASP.NET Core, pour que l'Application et les tests n'en dépendent pas.
/// </summary>
/// <remarks>
/// Le corps est conservé tel quel : une signature HMAC se calcule sur les octets exacts reçus, et le brut est
/// enregistré (<c>InboundWebhookLog</c>, M1.2.2) avant tout traitement.
/// </remarks>
public sealed class RawWebhook
{
    private RawWebhook(
        ReadOnlyMemory<byte> body,
        Dictionary<string, string> headers,
        Dictionary<string, string> query,
        DateTimeOffset receivedAt)
    {
        Body = body;
        Headers = headers;
        Query = query;
        ReceivedAt = receivedAt;
    }

    /// <summary>Corps de la requête, octet pour octet.</summary>
    public ReadOnlyMemory<byte> Body { get; }

    /// <summary>En-têtes, noms insensibles à la casse. Une valeur multiple est jointe par une virgule.</summary>
    public IReadOnlyDictionary<string, string> Headers { get; }

    /// <summary>Paramètres de l'URL, noms insensibles à la casse.</summary>
    public IReadOnlyDictionary<string, string> Query { get; }

    /// <summary>Instant de réception côté 24Agent, en UTC.</summary>
    public DateTimeOffset ReceivedAt { get; }

    /// <summary>Crée un webhook. Les dictionnaires fournis sont copiés : les modifier ensuite est sans effet.</summary>
    public static RawWebhook Create(
        ReadOnlyMemory<byte> body,
        IEnumerable<KeyValuePair<string, string>>? headers,
        IEnumerable<KeyValuePair<string, string>>? query,
        DateTimeOffset receivedAt) =>
        new(body, ToCaseInsensitive(headers), ToCaseInsensitive(query), receivedAt);

    private static Dictionary<string, string> ToCaseInsensitive(IEnumerable<KeyValuePair<string, string>>? source)
    {
        var copy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (source is null)
        {
            return copy;
        }

        foreach (var (key, value) in source)
        {
            copy[key] = value;
        }

        return copy;
    }
}
