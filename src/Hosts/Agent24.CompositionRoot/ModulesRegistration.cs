using System.Reflection;
using Agent24.Tenancy.Infrastructure;
using Agent24.Channels.Infrastructure;
using Agent24.Conversations.Infrastructure;
using Agent24.Agent.Infrastructure;
using Agent24.Catalog.Infrastructure;
using Agent24.Orders.Infrastructure;
using Agent24.Payments.Infrastructure;
using Agent24.Infrastructure.Core.Integration;
using Agent24.Infrastructure.Core.Messaging;
using Agent24.Infrastructure.Core.Persistence;
using Agent24.Infrastructure.Core.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Agent24.CompositionRoot;

/// <summary>Seul endroit qui connaît tous les modules : les hôtes l'appellent pour assembler l'application.</summary>
public static class ModulesRegistration
{
    public static IServiceCollection AddAgent24Modules(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddMultiTenancy();
        services.AddSecretProtection(configuration);
        services.AddIntegrationMessaging();
        services.AddDispatcher(ApplicationAssemblies());
        services.AddDispatcherBehaviors();

        services.AddTenancyModule(configuration);
        services.AddChannelsModule(configuration);
        services.AddConversationsModule();
        services.AddAgentModule();
        services.AddCatalogModule();
        services.AddOrdersModule();
        services.AddPaymentsModule();

        return services;
    }

    /// <summary>
    /// Traitements de fond du Worker : relais des outbox et consommateurs RabbitMQ déclarés par les modules.
    /// À appeler après <see cref="AddAgent24Modules"/>.
    /// </summary>
    public static IServiceCollection AddAgent24BackgroundMessaging(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOutboxRelay(configuration);
        services.AddRabbitMqConsumers(configuration);
        return services;
    }

    /// <summary>Assemblies Application de chaque module, scannées pour trouver les handlers.</summary>
    private static Assembly[] ApplicationAssemblies() =>
    [
        Agent24.Tenancy.Application.AssemblyReference.Assembly,
        Agent24.Channels.Application.AssemblyReference.Assembly,
        Agent24.Conversations.Application.AssemblyReference.Assembly,
        Agent24.Agent.Application.AssemblyReference.Assembly,
        Agent24.Catalog.Application.AssemblyReference.Assembly,
        Agent24.Orders.Application.AssemblyReference.Assembly,
        Agent24.Payments.Application.AssemblyReference.Assembly,
    ];
}
