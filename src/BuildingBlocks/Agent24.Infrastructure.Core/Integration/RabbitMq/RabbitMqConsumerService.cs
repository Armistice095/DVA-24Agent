using Agent24.Infrastructure.Core.Integration.Inbox;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Agent24.Infrastructure.Core.Integration.RabbitMq;

/// <summary>
/// Consomme les files déclarées. Une « session » = une connexion et un canal par consommateur ; à la moindre
/// coupure (connexion, canal, consommateur annulé), la session est détruite puis recréée.
/// </summary>
internal sealed class RabbitMqConsumerService(
    IOptions<RabbitMqOptions> options,
    IEnumerable<ConsumerRegistration> consumers,
    MessageProcessor processor,
    ILogger<RabbitMqConsumerService> logger)
    : BackgroundService
{
    private readonly RabbitMqOptions _options = options.Value;
    private readonly RabbitMqTopology _topology = new(options.Value);
    private readonly IReadOnlyList<ConsumerRegistration> _consumers = consumers.ToList();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_consumers.Count == 0)
        {
            logger.LogInformation("Aucun consommateur déclaré.");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunSessionAsync(stoppingToken);
            }
            catch (Exception) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Session RabbitMQ interrompue");
            }

            try
            {
                await Task.Delay(_options.ReconnectDelay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task RunSessionAsync(CancellationToken stoppingToken)
    {
        var broken = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handlers = new CancellationTokenSource();
        var session = new Session(stoppingToken, handlers.Token);

        await using var connection = await _options
            .CreateConnectionFactory("agent24-consumer")
            .CreateConnectionAsync(stoppingToken);

        connection.ConnectionShutdownAsync += (_, args) =>
        {
            broken.TrySetResult(args.ReplyText);
            return Task.CompletedTask;
        };

        var subscriptions = new List<(IChannel Channel, string Tag)>();

        try
        {
            await using (var setup = await connection.CreateChannelAsync(cancellationToken: stoppingToken))
            {
                await _topology.DeclareAsync(setup, _consumers, stoppingToken);
            }

            foreach (var registration in _consumers)
            {
                var channel = await connection.CreateChannelAsync(
                    new CreateChannelOptions(
                        publisherConfirmationsEnabled: false,
                        publisherConfirmationTrackingEnabled: false,
                        consumerDispatchConcurrency: _options.ConsumerConcurrency),
                    stoppingToken);

                channel.ChannelShutdownAsync += (_, args) =>
                {
                    broken.TrySetResult(args.ReplyText);
                    return Task.CompletedTask;
                };

                await channel.BasicQosAsync(0, _options.PrefetchCount, global: false, stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += (_, delivery) => OnReceivedAsync(session, channel, registration, delivery);
                consumer.UnregisteredAsync += (_, _) =>
                {
                    broken.TrySetResult("Consommateur annulé par le broker");
                    return Task.CompletedTask;
                };

                var tag = await channel.BasicConsumeAsync(
                    _topology.QueueOf(registration.ConsumerName),
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                subscriptions.Add((channel, tag));
            }

            logger.LogInformation("{Count} consommateur(s) RabbitMQ actif(s)", subscriptions.Count);

            var reason = await broken.Task.WaitAsync(stoppingToken);
            logger.LogWarning("Session RabbitMQ perdue : {Reason}", reason);
        }
        finally
        {
            await StopSessionAsync(session, subscriptions, handlers);
        }
    }

    private async Task StopSessionAsync(
        Session session,
        List<(IChannel Channel, string Tag)> subscriptions,
        CancellationTokenSource handlers)
    {
        session.Close();

        using var deadline = new CancellationTokenSource(_options.DrainTimeout);

        foreach (var (channel, tag) in subscriptions)
        {
            try
            {
                if (channel.IsOpen)
                {
                    await channel.BasicCancelAsync(tag, cancellationToken: deadline.Token);
                }
            }
            catch (Exception ex)
            {
                logger.LogDebug(ex, "Annulation d'un consommateur impossible");
            }
        }

        // Laisse les traitements en cours se terminer et s'acquitter avant de fermer les canaux.
        while (session.InFlight > 0 && !deadline.IsCancellationRequested)
        {
            await Task.Delay(50, CancellationToken.None);
        }

        await handlers.CancelAsync();

        // Les canaux sont fermés avec la connexion.
    }

    private async Task OnReceivedAsync(
        Session session,
        IChannel channel,
        ConsumerRegistration registration,
        BasicDeliverEventArgs delivery)
    {
        session.Enter();
        try
        {
            if (session.IsClosing)
            {
                // Rendu à la file sans compter comme un échec (basic.nack).
                await SettleAsync(() => channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true));
                return;
            }

            // La copie du contenu a lieu ici, avant toute attente.
            var envelope = MessageEnvelope.FromDelivery(delivery.BasicProperties, delivery.Body);

            ProcessingOutcome outcome;
            try
            {
                outcome = await processor.ProcessAsync(registration, envelope, session.HandlerToken);
            }
            catch (Exception) when (session.HandlerToken.IsCancellationRequested)
            {
                await SettleAsync(() => channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true));
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(
                    ex,
                    "Échec de {Consumer} sur le message {MessageId}",
                    registration.ConsumerName,
                    envelope.MessageId);

                // basic.reject compte comme un échec : relance différée, puis dead-letter après la limite.
                await SettleAsync(() => channel.BasicRejectAsync(delivery.DeliveryTag, requeue: true));
                return;
            }

            await SettleAsync(() => outcome == ProcessingOutcome.Invalid
                ? channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false)
                : channel.BasicAckAsync(delivery.DeliveryTag, multiple: false));
        }
        finally
        {
            session.Leave();
        }
    }

    private async Task SettleAsync(Func<ValueTask> settle)
    {
        try
        {
            await settle();
        }
        catch (Exception ex)
        {
            // Canal perdu : le broker redélivrera le message, l'inbox évitera un double effet.
            logger.LogWarning(ex, "Acquittement impossible");
        }
    }

    private sealed class Session(CancellationToken stoppingToken, CancellationToken handlerToken)
    {
        private int _inFlight;
        private volatile bool _closed;

        public CancellationToken HandlerToken { get; } = handlerToken;

        public bool IsClosing => _closed || stoppingToken.IsCancellationRequested;

        public int InFlight => Volatile.Read(ref _inFlight);

        public void Enter() => Interlocked.Increment(ref _inFlight);

        public void Leave() => Interlocked.Decrement(ref _inFlight);

        public void Close() => _closed = true;
    }
}
