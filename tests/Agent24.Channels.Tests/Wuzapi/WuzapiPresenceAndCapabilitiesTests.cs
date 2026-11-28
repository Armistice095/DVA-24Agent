using System.Net;
using System.Text.Json;
using Agent24.Channels.Contracts.Messages;
using Agent24.Channels.Contracts.Providers;
using Agent24.Channels.Domain;
using Agent24.Channels.Infrastructure.Wuzapi;
using static Agent24.Channels.Tests.Wuzapi.WuzapiTestKit;

namespace Agent24.Channels.Tests.Wuzapi;

/// <summary>M1.1.3 : présence, accusé de lecture (au mieux) et capacités du canal.</summary>
public class WuzapiPresenceAndCapabilitiesTests
{
    [Theory]
    [InlineData(PresenceState.Composing, "composing")]
    [InlineData(PresenceState.Paused, "paused")]
    public async Task La_presence_est_envoyee_a_l_endpoint_de_presence(PresenceState state, string expected)
    {
        var api = new StubHandler((_, _) => Json(HttpStatusCode.OK, """{"code":200,"success":true}"""));

        await NewProvider(api).SetPresenceAsync(state, "22997000000", NewConnection(), CancellationToken.None);

        var request = Assert.Single(api.Requests);
        Assert.Equal("http://wuzapi.test:8080/chat/presence", request.Uri.ToString());
        Assert.Equal(UserToken, request.Token);

        var body = JsonDocument.Parse(request.Body!).RootElement;
        Assert.Equal("22997000000", body.GetProperty("Phone").GetString());
        Assert.Equal(expected, body.GetProperty("State").GetString());
    }

    [Fact]
    public async Task L_accuse_de_lecture_designe_la_conversation_et_le_message()
    {
        var api = new StubHandler((_, _) => Json(HttpStatusCode.OK, """{"code":200,"success":true}"""));

        await NewProvider(api).MarkAsReadAsync("22997000000", "3EB0ABC123", NewConnection(), CancellationToken.None);

        var request = Assert.Single(api.Requests);
        Assert.Equal("http://wuzapi.test:8080/chat/markread", request.Uri.ToString());

        var body = JsonDocument.Parse(request.Body!).RootElement;
        Assert.Equal("3EB0ABC123", Assert.Single(body.GetProperty("Id").EnumerateArray()).GetString());
        Assert.Equal("22997000000", body.GetProperty("ChatPhone").GetString());
        Assert.Equal("22997000000", body.GetProperty("SenderPhone").GetString());
        Assert.Equal("22997000000@s.whatsapp.net", body.GetProperty("Chat").GetString());
        Assert.Equal("22997000000@s.whatsapp.net", body.GetProperty("Sender").GetString());
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    public async Task Un_refus_de_wuzapi_ne_casse_ni_la_presence_ni_l_accuse_de_lecture(HttpStatusCode status)
    {
        var api = new StubHandler((_, _) => Json(status, """{"error":"no session"}"""));
        var provider = NewProvider(api);

        await provider.SetPresenceAsync(PresenceState.Composing, "22997000000", NewConnection(), CancellationToken.None);
        await provider.MarkAsReadAsync("22997000000", "3EB0ABC123", NewConnection(), CancellationToken.None);

        Assert.Equal(2, api.Requests.Count);
    }

    [Fact]
    public async Task Une_panne_reseau_ne_casse_ni_la_presence_ni_l_accuse_de_lecture()
    {
        var api = new StubHandler((_, _) => throw new HttpRequestException("injoignable"));
        var provider = NewProvider(api);

        await provider.SetPresenceAsync(PresenceState.Paused, "22997000000", NewConnection(), CancellationToken.None);
        await provider.MarkAsReadAsync("22997000000", "3EB0ABC123", NewConnection(), CancellationToken.None);
    }

    [Fact]
    public async Task Une_connexion_incomplete_rend_ces_operations_sans_effet_au_lieu_de_lever()
    {
        var api = new StubHandler((_, _) => Json(HttpStatusCode.OK, "{}"));
        var provider = NewProvider(api);
        var noToken = NewConnection(secrets: new Dictionary<string, string> { ["baseUrl"] = BaseUrl });

        await provider.SetPresenceAsync(PresenceState.Composing, "22997000000", noToken, CancellationToken.None);
        await provider.MarkAsReadAsync("22997000000", "3EB0ABC123", noToken, CancellationToken.None);
        await provider.MarkAsReadAsync("", "3EB0ABC123", NewConnection(), CancellationToken.None);
        await provider.SetPresenceAsync(PresenceState.Composing, " ", NewConnection(), CancellationToken.None);

        Assert.Empty(api.Requests);
    }

    [Fact]
    public async Task L_annulation_se_propage_depuis_la_presence()
    {
        using var cts = new CancellationTokenSource();
        var api = new StubHandler((_, _) =>
        {
            cts.Cancel();
            throw new OperationCanceledException(cts.Token);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            NewProvider(api).SetPresenceAsync(PresenceState.Composing, "22997000000", NewConnection(), cts.Token));
    }

    [Fact]
    public async Task Les_capacites_decrivent_wuzapi()
    {
        var capabilities = await NewProvider().GetCapabilitiesAsync(NewConnection(), CancellationToken.None);

        Assert.True(capabilities.SupportsReadReceipts);
        Assert.True(capabilities.SupportsTypingIndicator);
        Assert.Equal(TimeSpan.FromSeconds(10), capabilities.TypingRefreshInterval);
        Assert.Null(capabilities.ReplyWindow);
        Assert.True(capabilities.SupportsOutbound(OutboundMessageType.Text));
        Assert.True(capabilities.SupportsOutbound(OutboundMessageType.Image));
        Assert.True(capabilities.SupportsOutbound(OutboundMessageType.Document));
        Assert.True(capabilities.IsWithinReplyWindow(lastInboundAt: null, now: DateTimeOffset.UtcNow));
    }

    [Fact]
    public async Task Les_capacites_refusent_avant_l_envoi_ce_que_wuzapi_ne_sait_pas_envoyer()
    {
        var options = new WuzapiOptions { BaseUrl = BaseUrl, MaxImageBytes = 1_000_000 };
        var capabilities = await NewProvider(options: options).GetCapabilitiesAsync(NewConnection(), CancellationToken.None);
        var url = new Uri("https://storage.example.test/x");

        OutboundMessage Image(string mime, long size) => OutboundMessage.CreateImage(
            Guid.NewGuid(), "22997000000", new OutboundMedia { Url = url, MimeType = mime, SizeBytes = size });

        Assert.True(capabilities.CheckOutbound(Image("image/jpeg", 500_000)).IsSuccess);
        Assert.True(capabilities.CheckOutbound(Image("image/png", 500_000)).IsSuccess);
        Assert.Equal("channels.outbound_media_type_not_allowed", capabilities.CheckOutbound(Image("image/gif", 10)).Error.Code);
        Assert.Equal("channels.outbound_media_too_large", capabilities.CheckOutbound(Image("image/jpeg", 2_000_000)).Error.Code);

        var pdf = OutboundMessage.CreateDocument(
            Guid.NewGuid(),
            "22997000000",
            new OutboundMedia { Url = url, MimeType = "application/pdf", SizeBytes = 1_000_000, FileName = "a.pdf" });
        Assert.True(capabilities.CheckOutbound(pdf).IsSuccess);
    }

    [Fact]
    public void L_adaptateur_declare_le_type_de_canal_wuzapi()
    {
        Assert.Equal(ChannelType.WhatsAppWuzapi, NewProvider().Type);
    }
}
