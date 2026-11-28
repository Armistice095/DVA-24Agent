using System.Reflection;
using Agent24.Application.Abstractions.Messaging;
using Agent24.Application.Abstractions.Tenancy;
using Microsoft.Extensions.DependencyInjection;

namespace Agent24.Infrastructure.Core.Messaging;

public static class DispatcherRegistration
{
    /// <summary>
    /// Enregistre le dispatcher et tous les handlers (IRequestHandler&lt;,&gt;) trouvés dans les assemblies fournies.
    /// </summary>
    public static IServiceCollection AddDispatcher(this IServiceCollection services, params Assembly[] handlerAssemblies)
    {
        services.AddScoped<ISender, Sender>();

        foreach (var assembly in handlerAssemblies)
        {
            var handlerTypes = assembly.GetTypes()
                .Where(t => t is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false });

            foreach (var type in handlerTypes)
            {
                var handlerInterfaces = type.GetInterfaces()
                    .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequestHandler<,>));

                foreach (var handlerInterface in handlerInterfaces)
                {
                    services.AddScoped(handlerInterface, type);
                }
            }
        }

        return services;
    }

    /// <summary>
    /// Enregistre les behaviors génériques communs. L'ordre d'enregistrement fixe l'ordre d'exécution
    /// (le premier est le plus externe).
    /// </summary>
    public static IServiceCollection AddDispatcherBehaviors(this IServiceCollection services)
    {
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(TenantResolutionBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(TransactionBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(PerformanceBehavior<,>));
        return services;
    }
}
