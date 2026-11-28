using System.Text.Json;
using Agent24.Application.Abstractions.Integration;
using Agent24.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Agent24.Infrastructure.Core.Integration.Inbox;

/// <summary>Description d'un consommateur : ce qu'il écoute et comment il traite un message.</summary>
public sealed class ConsumerRegistration
{
    private ConsumerRegistration(
        string consumerName,
        string messageName,
        Func<ReadOnlyMemory<byte>, IIntegrationMessage> deserialize,
        Func<IServiceProvider, IIntegrationMessage, Guid, Guid, CancellationToken, Task<InboxResult>> dispatch)
    {
        ConsumerName = consumerName;
        MessageName = messageName;
        Deserialize = deserialize;
        Dispatch = dispatch;
    }

    public string ConsumerName { get; }

    public string MessageName { get; }

    /// <summary>Le type vient de l'enregistrement, jamais d'une valeur reçue du broker.</summary>
    internal Func<ReadOnlyMemory<byte>, IIntegrationMessage> Deserialize { get; }

    /// <summary>Paramètres : portée, message, identifiant du message, tenant.</summary>
    internal Func<IServiceProvider, IIntegrationMessage, Guid, Guid, CancellationToken, Task<InboxResult>> Dispatch { get; }

    internal static ConsumerRegistration Create<TMessage, THandler, TDbContext>(string consumerName)
        where TMessage : class, IIntegrationMessage
        where THandler : class, IIntegrationMessageHandler<TMessage>
        where TDbContext : ModuleDbContext =>
        new(
            consumerName,
            MessageContract.NameOf(typeof(TMessage)),
            body => JsonSerializer.Deserialize<TMessage>(body.Span, MessageContract.SerializerOptions)
                ?? throw new JsonException("Le contenu du message est vide."),
            (services, message, messageId, tenantId, cancellationToken) =>
            {
                var dbContext = services.GetRequiredService<TDbContext>();
                var handler = services.GetRequiredService<THandler>();

                return InboxGuard.ExecuteOnceAsync(
                    dbContext,
                    consumerName,
                    messageId,
                    tenantId,
                    ct => handler.Handle((TMessage)message, ct),
                    cancellationToken);
            });
}
