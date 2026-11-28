using System.Diagnostics;
using System.Text.Json;
using Agent24.Infrastructure.Core.Integration.RabbitMq;
using Agent24.Infrastructure.Core.Tenancy;
using Agent24.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Agent24.Infrastructure.Core.Integration.Inbox;

public enum ProcessingOutcome
{
    Processed,
    Duplicate,

    /// <summary>Message inexploitable : aucune nouvelle tentative ne le corrigera.</summary>
    Invalid,
}

/// <summary>
/// Traite un message reçu, indépendamment du transport : nouvelle portée, tenant restauré,
/// corrélation, puis handler protégé par l'inbox. Les exceptions remontent à l'appelant.
/// </summary>
public sealed class MessageProcessor(IServiceScopeFactory scopeFactory, ILogger<MessageProcessor> logger)
{
    /// <summary>Source des traces de consommation (à brancher sur OpenTelemetry en M0.7).</summary>
    public static readonly ActivitySource ActivitySource = new("Agent24.Messaging");

    public async Task<ProcessingOutcome> ProcessAsync(
        ConsumerRegistration registration,
        MessageEnvelope envelope,
        CancellationToken cancellationToken)
    {
        if (envelope.MessageId == Guid.Empty
            || envelope.TenantId == Guid.Empty
            || envelope.Type != registration.MessageName)
        {
            logger.LogError(
                "Message invalide pour {Consumer} : identifiant {MessageId}, tenant {TenantId}, type {MessageType}",
                registration.ConsumerName,
                envelope.MessageId,
                envelope.TenantId,
                envelope.Type);
            return ProcessingOutcome.Invalid;
        }

        IIntegrationMessage message;
        try
        {
            message = registration.Deserialize(envelope.Body);
        }
        catch (JsonException ex)
        {
            logger.LogError(
                ex,
                "Contenu illisible du message {MessageId} pour {Consumer}",
                envelope.MessageId,
                registration.ConsumerName);
            return ProcessingOutcome.Invalid;
        }

        using var activity = ActivitySource.StartActivity(
            registration.ConsumerName,
            ActivityKind.Consumer,
            envelope.TraceParent);
        await using var scope = scopeFactory.CreateAsyncScope();

        // Avant tout accès à la base : le tenant est transmis à PostgreSQL à l'ouverture de la connexion.
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetTenant(envelope.TenantId);
        scope.ServiceProvider.GetRequiredService<MessageContext>().SetCorrelationId(envelope.CorrelationId);

        using var logScope = logger.BeginScope(new Dictionary<string, object>
        {
            ["TenantId"] = envelope.TenantId,
            ["CorrelationId"] = envelope.CorrelationId,
            ["MessageId"] = envelope.MessageId,
        });

        var result = await registration.Dispatch(
            scope.ServiceProvider,
            message,
            envelope.MessageId,
            envelope.TenantId,
            cancellationToken);

        return result == InboxResult.Processed ? ProcessingOutcome.Processed : ProcessingOutcome.Duplicate;
    }
}
