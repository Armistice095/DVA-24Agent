using System.Globalization;
using System.Text;
using RabbitMQ.Client;

namespace Agent24.Infrastructure.Core.Integration.RabbitMq;

/// <summary>Message tel qu'il circule sur le broker : métadonnées et contenu JSON.</summary>
public sealed record MessageEnvelope(
    Guid MessageId,
    Guid TenantId,
    string Type,
    ReadOnlyMemory<byte> Body,
    string CorrelationId,
    string? TraceParent)
{
    private const string TenantHeader = "x-tenant-id";

    // Nom distinct de « traceparent », que le client RabbitMQ peut écrire lui-même.
    private const string TraceHeader = "x-trace-parent";

    internal BasicProperties ToProperties()
    {
        var headers = new Dictionary<string, object?>
        {
            [TenantHeader] = TenantId.ToString("D", CultureInfo.InvariantCulture),
        };

        if (TraceParent is not null)
        {
            headers[TraceHeader] = TraceParent;
        }

        return new BasicProperties
        {
            MessageId = MessageId.ToString("D", CultureInfo.InvariantCulture),
            Type = Type,
            ContentType = "application/json",
            CorrelationId = CorrelationId,
            DeliveryMode = DeliveryModes.Persistent,
            Headers = headers,
        };
    }

    /// <summary>
    /// Lit un message reçu. Les valeurs absentes ou illisibles deviennent vides : le traitement les rejette.
    /// Le contenu est copié, car le tampon du client n'est valable que pendant la réception.
    /// </summary>
    internal static MessageEnvelope FromDelivery(IReadOnlyBasicProperties properties, ReadOnlyMemory<byte> body)
    {
        _ = Guid.TryParse(properties.MessageId, out var messageId);
        _ = Guid.TryParse(ReadHeader(properties, TenantHeader), out var tenantId);

        return new MessageEnvelope(
            messageId,
            tenantId,
            properties.Type ?? string.Empty,
            body.ToArray(),
            properties.CorrelationId ?? messageId.ToString("N"),
            ReadHeader(properties, TraceHeader));
    }

    // AMQP transporte les chaînes d'en-tête sous forme d'octets.
    private static string? ReadHeader(IReadOnlyBasicProperties properties, string name) =>
        properties.Headers is not null && properties.Headers.TryGetValue(name, out var value)
            ? value switch
            {
                byte[] bytes => Encoding.UTF8.GetString(bytes),
                string text => text,
                _ => null,
            }
            : null;
}
