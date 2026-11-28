using System.Text;
using Agent24.Infrastructure.Core.Integration.RabbitMq;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using RabbitMQ.Client.Exceptions;

namespace Agent24.Infrastructure.Core.Integration.Outbox;

/// <summary>
/// Transmet au broker les messages en attente. Garantie « au moins une fois » : une ligne n'est marquée
/// traitée qu'après la confirmation du broker ; un arrêt brutal entre les deux provoque une republication
/// avec le même identifiant, que l'inbox du consommateur ignore. L'ordre de publication n'est pas garanti.
/// Plusieurs instances peuvent tourner ensemble (FOR UPDATE SKIP LOCKED).
/// </summary>
public sealed class OutboxRelay : IAsyncDisposable
{
    private const int MaxErrorLength = 2000;

    private readonly IMessagePublisher _publisher;
    private readonly OutboxRelayOptions _options;
    private readonly IReadOnlyList<OutboxSource> _sources;
    private readonly ILogger<OutboxRelay> _logger;
    private readonly Lazy<NpgsqlDataSource> _dataSource;

    public OutboxRelay(
        IMessagePublisher publisher,
        IOptions<OutboxRelayOptions> options,
        IEnumerable<OutboxSource> sources,
        ILogger<OutboxRelay> logger)
    {
        _publisher = publisher;
        _options = options.Value;
        _sources = sources.DistinctBy(s => s.Schema).ToList();
        _logger = logger;
        _dataSource = new Lazy<NpgsqlDataSource>(() =>
        {
            if (string.IsNullOrWhiteSpace(_options.ConnectionString))
            {
                throw new InvalidOperationException(
                    "Outbox:ConnectionString est obligatoire (rôle PostgreSQL agent24_relay).");
            }

            return NpgsqlDataSource.Create(_options.ConnectionString);
        });
    }

    public bool HasSources => _sources.Count > 0;

    /// <summary>Traite un lot par schéma.</summary>
    /// <returns>Vrai si au moins un lot complet a été publié : il reste probablement du travail.</returns>
    public async Task<bool> RunOnceAsync(CancellationToken cancellationToken)
    {
        var moreWork = false;

        foreach (var source in _sources)
        {
            var published = await RelayBatchAsync(source, cancellationToken);
            moreWork |= published >= _options.BatchSize;
        }

        return moreWork;
    }

    /// <summary>Supprime les lignes d'outbox publiées et les entrées d'inbox expirées.</summary>
    public async Task CleanupAsync(CancellationToken cancellationToken)
    {
        foreach (var source in _sources)
        {
            await using var connection = await _dataSource.Value.OpenConnectionAsync(cancellationToken);
            await using var command = new NpgsqlCommand(
                $"""
                 DELETE FROM {source.QuotedSchema}.outbox_messages WHERE processed_at < now() - @outbox;
                 DELETE FROM {source.QuotedSchema}.inbox_messages WHERE processed_at < now() - @inbox;
                 """,
                connection);
            command.Parameters.AddWithValue("outbox", _options.ProcessedOutboxRetention);
            command.Parameters.AddWithValue("inbox", _options.InboxRetention);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_dataSource.IsValueCreated)
        {
            await _dataSource.Value.DisposeAsync();
        }
    }

    private async Task<int> RelayBatchAsync(OutboxSource source, CancellationToken cancellationToken)
    {
        await using var connection = await _dataSource.Value.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var pending = await LockPendingAsync(source, connection, transaction, cancellationToken);
        var published = 0;

        foreach (var row in pending)
        {
            try
            {
                await _publisher.PublishAsync(row.ToEnvelope(), cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(
                    ex,
                    "Publication impossible du message {MessageId} ({MessageType}), tentative {Attempt}",
                    row.Id,
                    row.Type,
                    row.Attempts + 1);

                await MarkFailedAsync(source, connection, transaction, row, ex.Message, cancellationToken);

                // Un refus du broker ne concerne que ce message. Toute autre erreur (broker injoignable,
                // délai dépassé) toucherait aussi les suivants : on arrête le lot.
                if (ex is PublishException)
                {
                    continue;
                }

                break;
            }

            await MarkProcessedAsync(source, connection, transaction, row.Id, cancellationToken);
            published++;
        }

        await transaction.CommitAsync(cancellationToken);
        return published;
    }

    private async Task<List<PendingRow>> LockPendingAsync(
        OutboxSource source,
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(
            $"""
             SELECT id, tenant_id, type, payload::text, correlation_id, trace_parent, attempts
             FROM {source.QuotedSchema}.outbox_messages
             WHERE processed_at IS NULL AND next_attempt_at <= now()
             ORDER BY sequence
             LIMIT @batch
             FOR UPDATE SKIP LOCKED
             """,
            connection,
            transaction);
        command.Parameters.AddWithValue("batch", _options.BatchSize);

        var rows = new List<PendingRow>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(new PendingRow(
                reader.GetGuid(0),
                reader.GetGuid(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.GetInt32(6)));
        }

        return rows;
    }

    private static async Task MarkProcessedAsync(
        OutboxSource source,
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid id,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(
            $"""
             UPDATE {source.QuotedSchema}.outbox_messages
             SET processed_at = clock_timestamp(), attempts = attempts + 1, last_error = NULL
             WHERE id = @id
             """,
            connection,
            transaction);
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task MarkFailedAsync(
        OutboxSource source,
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        PendingRow row,
        string error,
        CancellationToken cancellationToken)
    {
        var factor = Math.Pow(2, Math.Min(row.Attempts, 20));
        var delay = TimeSpan.FromMilliseconds(Math.Min(
            _options.RetryBaseDelay.TotalMilliseconds * factor,
            _options.RetryMaxDelay.TotalMilliseconds));

        await using var command = new NpgsqlCommand(
            $"""
             UPDATE {source.QuotedSchema}.outbox_messages
             SET attempts = attempts + 1, last_error = @error, next_attempt_at = clock_timestamp() + @delay
             WHERE id = @id
             """,
            connection,
            transaction);
        command.Parameters.AddWithValue("id", row.Id);
        command.Parameters.AddWithValue("error", error.Length > MaxErrorLength ? error[..MaxErrorLength] : error);
        command.Parameters.AddWithValue("delay", delay);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private sealed record PendingRow(
        Guid Id,
        Guid TenantId,
        string Type,
        string Payload,
        string CorrelationId,
        string? TraceParent,
        int Attempts)
    {
        public MessageEnvelope ToEnvelope() =>
            new(Id, TenantId, Type, Encoding.UTF8.GetBytes(Payload), CorrelationId, TraceParent);
    }
}
