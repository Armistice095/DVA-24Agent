using System.Net;
using Agent24.Channels.Application.Providers;
using Agent24.Channels.Application.Security;
using Agent24.Channels.Contracts.Messages;
using Agent24.Channels.Domain;
using Agent24.Channels.Infrastructure.Wuzapi;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using static Agent24.Channels.Tests.Wuzapi.WuzapiTestKit;

namespace Agent24.Channels.Tests.Wuzapi;

/// <summary>
/// M1.1.3 : enregistrement (désactivé hors développement) et résilience HTTP (Polly) avec le vrai conteneur de services.
/// Les délais de reprise sont ramenés à une milliseconde pour que les tests restent rapides.
/// </summary>
public class WuzapiRegistrationAndResilienceTests
{
    private static ServiceProvider Build(bool enabled, StubHandler? api = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Wuzapi:Enabled"] = enabled ? "true" : "false",
                ["Wuzapi:BaseUrl"] = BaseUrl,
                ["Wuzapi:MaxRetries"] = "2",
                ["Wuzapi:RetryBaseDelay"] = "00:00:00.001",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Secrets);
        services.AddWuzapiChannel(configuration);
        services.AddSingleton<IChannelProviderRegistry, ChannelProviderRegistry>();

        if (api is not null)
        {
            // Remplace le transport réel : la chaîne de résilience reste celle de la production.
            services.AddHttpClient(WuzapiChannelProvider.ApiHttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => api);
        }

        return services.BuildServiceProvider();
    }

    private static Task<SendResult> SendTextAsync(ServiceProvider provider) =>
        provider.GetServices<IChannelProvider>().Single().SendAsync(
            OutboundMessage.CreateText(Guid.NewGuid(), "22997000000", "x"), NewConnection(), CancellationToken.None);

    [Fact]
    public void Wuzapi_est_absent_du_registre_tant_qu_il_n_est_pas_active()
    {
        using var provider = Build(enabled: false);

        Assert.Empty(provider.GetServices<IChannelProvider>());

        var resolved = provider.GetRequiredService<IChannelProviderRegistry>().Resolve(ChannelType.WhatsAppWuzapi);
        Assert.True(resolved.IsFailure);
        Assert.Equal("channels.provider_not_found", resolved.Error.Code);
    }

    [Fact]
    public void Active_il_est_decouvert_par_le_registre_comme_singleton()
    {
        using var provider = Build(enabled: true);

        var registry = provider.GetRequiredService<IChannelProviderRegistry>();
        var first = registry.Resolve(ChannelType.WhatsAppWuzapi);

        Assert.True(first.IsSuccess);
        Assert.IsType<WuzapiChannelProvider>(first.Value);
        Assert.Same(first.Value, provider.GetServices<IChannelProvider>().Single());
    }

    [Fact]
    public async Task Un_echec_passager_est_retente_puis_reussit()
    {
        var api = new StubHandler((_, attempt) => attempt < 3 ? Json(HttpStatusCode.ServiceUnavailable, "{}") : Sent("3EB0RETRY"));
        using var provider = Build(enabled: true, api);

        var result = await SendTextAsync(provider);

        Assert.True(result.IsSuccess);
        Assert.Equal("3EB0RETRY", result.ExternalMessageId);
        Assert.Equal(3, api.Requests.Count);

        // Le même corps, donc le même identifiant de dédoublonnage, est renvoyé à chaque tentative.
        Assert.Single(api.Requests.Select(r => r.Body).Distinct());
    }

    [Fact]
    public async Task Un_echec_persistant_s_arrete_apres_les_tentatives_prevues_et_reste_passager()
    {
        var api = new StubHandler((_, _) => Json(HttpStatusCode.BadGateway, "{}"));
        using var provider = Build(enabled: true, api);

        var result = await SendTextAsync(provider);

        Assert.Equal(SendFailureKind.Transient, result.FailureKind);
        Assert.Equal(3, api.Requests.Count);
    }

    [Fact]
    public async Task Une_erreur_reseau_est_retentee_puis_signalee_comme_passagere()
    {
        var api = new StubHandler((_, _) => throw new HttpRequestException("réseau"));
        using var provider = Build(enabled: true, api);

        var result = await SendTextAsync(provider);

        Assert.Equal(SendFailureKind.Transient, result.FailureKind);
        Assert.Equal(3, api.Requests.Count);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    public async Task Un_refus_definitif_n_est_pas_retente(HttpStatusCode status)
    {
        var api = new StubHandler((_, _) => Json(status, """{"error":"refus"}"""));
        using var provider = Build(enabled: true, api);

        var result = await SendTextAsync(provider);

        Assert.False(result.IsRetryable);
        Assert.Single(api.Requests);
    }
}
