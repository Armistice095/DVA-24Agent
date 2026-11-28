using System.Text.RegularExpressions;
using Agent24.Application.Abstractions.Integration;
using Agent24.Infrastructure.Core.Integration.Inbox;
using Agent24.Infrastructure.Core.Integration.Outbox;
using Agent24.Infrastructure.Core.Integration.RabbitMq;
using Agent24.SharedKernel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Agent24.Infrastructure.Core.Integration;

public static partial class MessagingRegistration
{
    /// <summary>Services communs à tous les hôtes (nécessaires à tout DbContext de module).</summary>
    public static IServiceCollection AddIntegrationMessaging(this IServiceCollection services)
    {
        services.TryAddScoped<MessageContext>();
        services.TryAddSingleton<MessageProcessor>();
        return services;
    }

    /// <summary>Déclare le schéma d'un module dont l'outbox doit être relayée.</summary>
    public static IServiceCollection AddOutboxSource(this IServiceCollection services, string schema)
    {
        services.AddSingleton(new OutboxSource(schema));
        return services;
    }

    /// <summary>
    /// Déclare un consommateur : une file dédiée, liée au nom du message, avec idempotence dans l'inbox
    /// du module (<typeparamref name="TDbContext"/>).
    /// </summary>
    /// <param name="services">Conteneur de services.</param>
    /// <param name="consumerName">
    /// Nom stable « module.action » (ex. « conversations.process-inbound-webhook ») : nom de la file et clé de l'inbox.
    /// Le renommer crée une nouvelle file et fait perdre la mémoire des messages déjà traités.
    /// </param>
    public static IServiceCollection AddIntegrationConsumer<TMessage, THandler, TDbContext>(
        this IServiceCollection services,
        string consumerName)
        where TMessage : class, IIntegrationMessage
        where THandler : class, IIntegrationMessageHandler<TMessage>
        where TDbContext : ModuleDbContext
    {
        if (!ConsumerNamePattern().IsMatch(consumerName))
        {
            throw new ArgumentException(
                $"Nom de consommateur non autorisé : « {consumerName} » (minuscules, chiffres, points et tirets).",
                nameof(consumerName));
        }

        var alreadyUsed = services.Any(d =>
            d.ServiceType == typeof(ConsumerRegistration)
            && d.ImplementationInstance is ConsumerRegistration existing
            && existing.ConsumerName == consumerName);

        if (alreadyUsed)
        {
            throw new InvalidOperationException($"Le consommateur « {consumerName} » est déjà déclaré.");
        }

        services.TryAddScoped<THandler>();
        services.AddSingleton(ConsumerRegistration.Create<TMessage, THandler, TDbContext>(consumerName));
        return services;
    }

    /// <summary>Relais outbox → RabbitMQ (hôte Worker).</summary>
    public static IServiceCollection AddOutboxRelay(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddRabbitMqOptions(configuration);
        services.AddOptions<OutboxRelayOptions>().Bind(configuration.GetSection(OutboxRelayOptions.SectionName));
        services.TryAddSingleton<IMessagePublisher, RabbitMqPublisher>();
        services.TryAddSingleton<OutboxRelay>();
        services.AddHostedService<OutboxRelayService>();
        return services;
    }

    /// <summary>Consommateurs RabbitMQ (hôte Worker).</summary>
    public static IServiceCollection AddRabbitMqConsumers(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddRabbitMqOptions(configuration);
        services.AddHostedService<RabbitMqConsumerService>();
        return services;
    }

    private static void AddRabbitMqOptions(this IServiceCollection services, IConfiguration configuration) =>
        services.AddOptions<RabbitMqOptions>().Bind(configuration.GetSection(RabbitMqOptions.SectionName));

    [GeneratedRegex("^[a-z0-9]+([.-][a-z0-9]+)*$")]
    private static partial Regex ConsumerNamePattern();
}
