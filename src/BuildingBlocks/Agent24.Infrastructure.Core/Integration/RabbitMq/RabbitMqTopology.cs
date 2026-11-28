using Agent24.Infrastructure.Core.Integration.Inbox;
using RabbitMQ.Client;

namespace Agent24.Infrastructure.Core.Integration.RabbitMq;

/// <summary>
/// Échanges et files. Le relais et les consommateurs déclarent la même topologie (opération idempotente),
/// pour qu'une file existe avant la première publication, quel que soit l'ordre de démarrage.
/// </summary>
/// <remarks>
/// RabbitMQ refuse de redéclarer une file avec des arguments différents (PRECONDITION_FAILED) : modifier
/// DeliveryLimit ou les délais impose de supprimer la file (ou de passer à des policies).
/// </remarks>
public sealed class RabbitMqTopology(RabbitMqOptions options)
{
    private static readonly TimeSpan UnroutedRetention = TimeSpan.FromDays(14);

    public string EventsExchange => options.NamePrefix + "agent24.events";

    public string DeadLetterExchange => options.NamePrefix + "agent24.dead-letter";

    public string UnroutedExchange => options.NamePrefix + "agent24.unrouted";

    /// <summary>Recueille les messages qu'aucun consommateur n'écoute : rien ne disparaît en silence.</summary>
    public string UnroutedQueue => UnroutedExchange;

    public string QueueOf(string consumerName) => options.NamePrefix + consumerName;

    public string DeadLetterQueueOf(string consumerName) => QueueOf(consumerName) + ".dead-letter";

    internal async Task DeclareAsync(
        IChannel channel,
        IEnumerable<ConsumerRegistration> consumers,
        CancellationToken cancellationToken)
    {
        await channel.ExchangeDeclareAsync(
            UnroutedExchange, ExchangeType.Fanout, durable: true, autoDelete: false,
            cancellationToken: cancellationToken);

        await DeclareQueueAsync(
            channel,
            UnroutedQueue,
            new Dictionary<string, object?>
            {
                ["x-queue-type"] = "quorum",
                ["x-message-ttl"] = (long)UnroutedRetention.TotalMilliseconds,
            },
            cancellationToken);
        await channel.QueueBindAsync(
            UnroutedQueue, UnroutedExchange, string.Empty, cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(
            EventsExchange, ExchangeType.Topic, durable: true, autoDelete: false,
            arguments: new Dictionary<string, object?> { ["alternate-exchange"] = UnroutedExchange },
            cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(
            DeadLetterExchange, ExchangeType.Direct, durable: true, autoDelete: false,
            cancellationToken: cancellationToken);

        foreach (var consumer in consumers)
        {
            var queue = QueueOf(consumer.ConsumerName);
            var deadLetterQueue = DeadLetterQueueOf(consumer.ConsumerName);

            await DeclareQueueAsync(
                channel,
                deadLetterQueue,
                new Dictionary<string, object?>
                {
                    ["x-queue-type"] = "quorum",
                    // Un message mort ne doit jamais être supprimé parce qu'on l'a relu trop de fois.
                    ["x-delivery-limit"] = -1,
                },
                cancellationToken);
            await channel.QueueBindAsync(
                deadLetterQueue, DeadLetterExchange, queue, cancellationToken: cancellationToken);

            await DeclareQueueAsync(
                channel,
                queue,
                new Dictionary<string, object?>
                {
                    ["x-queue-type"] = "quorum",
                    ["x-delivery-limit"] = options.DeliveryLimit,
                    ["x-delayed-retry-type"] = "failed",
                    ["x-delayed-retry-min"] = (long)options.RetryMinDelay.TotalMilliseconds,
                    ["x-delayed-retry-max"] = (long)options.RetryMaxDelay.TotalMilliseconds,
                    ["x-dead-letter-exchange"] = DeadLetterExchange,
                    ["x-dead-letter-routing-key"] = queue,
                    // « at-least-once » exige « reject-publish ».
                    ["x-dead-letter-strategy"] = "at-least-once",
                    ["x-overflow"] = "reject-publish",
                },
                cancellationToken);
            await channel.QueueBindAsync(
                queue, EventsExchange, consumer.MessageName, cancellationToken: cancellationToken);
        }
    }

    private static Task DeclareQueueAsync(
        IChannel channel,
        string queue,
        IDictionary<string, object?> arguments,
        CancellationToken cancellationToken) =>
        channel.QueueDeclareAsync(
            queue, durable: true, exclusive: false, autoDelete: false,
            arguments: arguments, cancellationToken: cancellationToken);
}
