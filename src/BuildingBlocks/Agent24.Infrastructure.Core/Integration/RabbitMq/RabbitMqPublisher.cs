using Agent24.Infrastructure.Core.Integration.Inbox;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace Agent24.Infrastructure.Core.Integration.RabbitMq;

/// <summary>
/// Publication avec confirmations du broker. Un seul canal, utilisé par un appel à la fois ;
/// il est recréé après toute erreur de connexion.
/// </summary>
public sealed class RabbitMqPublisher(
    IOptions<RabbitMqOptions> options,
    IEnumerable<ConsumerRegistration> consumers)
    : IMessagePublisher, IAsyncDisposable
{
    private readonly RabbitMqOptions _options = options.Value;
    private readonly RabbitMqTopology _topology = new(options.Value);
    private readonly IReadOnlyList<ConsumerRegistration> _consumers = consumers.ToList();
    private readonly SemaphoreSlim _gate = new(1, 1);

    private IConnection? _connection;
    private IChannel? _channel;

    public async Task PublishAsync(MessageEnvelope envelope, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(_options.PublishTimeout);

            try
            {
                var channel = await GetChannelAsync(timeout.Token);

                // Avec le suivi des confirmations, l'appel échoue si le broker refuse ou retourne le message.
                await channel.BasicPublishAsync(
                    _topology.EventsExchange,
                    envelope.Type,
                    mandatory: true,
                    basicProperties: envelope.ToProperties(),
                    body: envelope.Body,
                    cancellationToken: timeout.Token);
            }
            catch (PublishException)
            {
                // Refus propre à ce message : le canal reste utilisable.
                throw;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                await ResetAsync();
                throw new TimeoutException(
                    $"Le broker n'a pas confirmé le message en {_options.PublishTimeout.TotalSeconds} s.");
            }
            catch
            {
                await ResetAsync();
                throw;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await ResetAsync();
        _gate.Dispose();
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken cancellationToken)
    {
        if (_channel is { IsOpen: true })
        {
            return _channel;
        }

        await ResetAsync();

        _connection = await _options
            .CreateConnectionFactory("agent24-publisher")
            .CreateConnectionAsync(cancellationToken);

        var channel = await _connection.CreateChannelAsync(
            new CreateChannelOptions(
                publisherConfirmationsEnabled: true,
                publisherConfirmationTrackingEnabled: true),
            cancellationToken);

        await _topology.DeclareAsync(channel, _consumers, cancellationToken);

        // Affecté seulement une fois la topologie déclarée.
        _channel = channel;
        return channel;
    }

    private async Task ResetAsync()
    {
        var connection = _connection;
        _connection = null;
        _channel = null;

        if (connection is null)
        {
            return;
        }

        try
        {
            // Fermer la connexion ferme aussi ses canaux.
            await connection.DisposeAsync();
        }
        catch (Exception)
        {
            // La connexion est déjà perdue : rien à récupérer.
        }
    }
}
