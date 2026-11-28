using Agent24.Channels.Application.Providers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Agent24.Channels.Infrastructure.Wuzapi;

public static class WuzapiChannelModule
{
    /// <summary>
    /// Enregistre l'adaptateur Wuzapi si <c>Wuzapi:Enabled</c> est vrai ; sans effet sinon (production).
    /// Le client HTTP de l'API porte la résilience (retry, délais, coupe-circuit) ; celui des médias sortants n'en a pas
    /// de propre : un média indisponible est un échec rapporté, la reprise appartient à M1.5.1.
    /// </summary>
    public static IServiceCollection AddWuzapiChannel(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var section = configuration.GetSection(WuzapiOptions.SectionName);
        services.Configure<WuzapiOptions>(section);

        if (!section.GetValue<bool>(nameof(WuzapiOptions.Enabled)))
        {
            return services;
        }

        var options = section.Get<WuzapiOptions>() ?? new WuzapiOptions();

        services.AddHttpClient(WuzapiChannelProvider.ApiHttpClientName)
            .AddStandardResilienceHandler(resilience =>
            {
                resilience.AttemptTimeout.Timeout = options.AttemptTimeout;
                resilience.TotalRequestTimeout.Timeout = options.TotalTimeout;
                resilience.Retry.MaxRetryAttempts = options.MaxRetries;
                resilience.Retry.Delay = options.RetryBaseDelay;
                // La fenêtre d'échantillonnage du coupe-circuit doit couvrir au moins deux tentatives.
                resilience.CircuitBreaker.SamplingDuration = options.AttemptTimeout * 3;
            });

        services.AddHttpClient(WuzapiChannelProvider.MediaHttpClientName, client =>
        {
            client.Timeout = options.TotalTimeout;
        });

        services.TryAddEnumerable(ServiceDescriptor.Singleton<IChannelProvider, WuzapiChannelProvider>());

        return services;
    }
}
