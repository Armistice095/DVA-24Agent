using Agent24.Channels.Application.Providers;
using Agent24.Channels.Contracts.Messages;
using Agent24.Channels.Contracts.Providers;
using Agent24.Channels.Domain;
using Agent24.SharedKernel;

namespace Agent24.Channels.Tests;

/// <summary>M1.1.2 : le registre sert l'adaptateur du bon type, sans base de données.</summary>
public class ChannelProviderRegistryTests
{
    [Fact]
    public void Le_registre_sert_l_adaptateur_du_type_demande()
    {
        var wuzapi = new FakeChannelProvider(ChannelType.WhatsAppWuzapi);
        var cloud = new FakeChannelProvider(ChannelType.WhatsAppCloud);
        var registry = new ChannelProviderRegistry([wuzapi, cloud]);

        var resolved = registry.Resolve(ChannelType.WhatsAppCloud);

        Assert.True(resolved.IsSuccess);
        Assert.Same(cloud, resolved.Value);
        Assert.Same(wuzapi, registry.Resolve(ChannelType.WhatsAppWuzapi).Value);
    }

    [Fact]
    public void Un_type_sans_adaptateur_donne_une_erreur_NotFound()
    {
        var registry = new ChannelProviderRegistry([new FakeChannelProvider(ChannelType.WhatsAppWuzapi)]);

        var result = registry.Resolve(ChannelType.Messenger);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        Assert.Equal("channels.provider_not_found", result.Error.Code);
    }

    [Fact]
    public void Un_registre_vide_ne_resout_rien_sans_lever_d_exception()
    {
        var registry = new ChannelProviderRegistry([]);

        Assert.True(registry.Resolve(ChannelType.WhatsAppWuzapi).IsFailure);
    }

    [Fact]
    public void Deux_adaptateurs_pour_le_meme_type_sont_refuses()
    {
        var first = new FakeChannelProvider(ChannelType.WhatsAppWuzapi);
        var second = new FakeChannelProvider(ChannelType.WhatsAppWuzapi);

        Assert.Throws<InvalidOperationException>(() => new ChannelProviderRegistry([first, second]));
    }

    /// <summary>Adaptateur minimal : il prouve que le contrat est implémentable tel qu'écrit.</summary>
    private sealed class FakeChannelProvider(ChannelType type) : IChannelProvider
    {
        public ChannelType Type { get; } = type;

        public bool VerifyWebhook(RawWebhook webhook, ChannelConnection connection) => true;

        public Task<InboundMessage?> ParseWebhookAsync(RawWebhook webhook, ChannelConnection connection, CancellationToken ct) =>
            Task.FromResult<InboundMessage?>(null);

        public Task<SendResult> SendAsync(OutboundMessage message, ChannelConnection connection, CancellationToken ct) =>
            Task.FromResult(SendResult.Success("fake-1"));

        public Task MarkAsReadAsync(string contactId, string externalMessageId, ChannelConnection connection, CancellationToken ct) =>
            Task.CompletedTask;

        public Task SetPresenceAsync(PresenceState state, string recipientId, ChannelConnection connection, CancellationToken ct) =>
            Task.CompletedTask;

        public Task<ProviderCapabilities> GetCapabilitiesAsync(ChannelConnection connection, CancellationToken ct) =>
            Task.FromResult(new ProviderCapabilities());
    }
}
