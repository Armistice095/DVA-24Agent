using Agent24.Channels.Contracts.Messages;
using Agent24.Channels.Contracts.Providers;

namespace Agent24.Channels.Tests;

/// <summary>M1.1.2 : limites d'un canal et fenêtre de réponse (sans base de données).</summary>
public class ProviderCapabilitiesTests
{
    private static readonly Guid MessageId = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Profil proche de WhatsApp Cloud : fenêtre de 24 h, images limitées, documents libres.</summary>
    private static ProviderCapabilities Cloud() => new()
    {
        SupportsReadReceipts = true,
        SupportsTypingIndicator = true,
        TypingRefreshInterval = TimeSpan.FromSeconds(8),
        ReplyWindow = TimeSpan.FromHours(24),
        MaxTextLength = 4096,
        MaxCaptionLength = 1024,
        Image = new MediaLimits { MaxBytes = 5 * 1024 * 1024, AllowedMimeTypes = ["image/jpeg", "image/png"] },
        Document = new MediaLimits { MaxBytes = 100L * 1024 * 1024 },
    };

    private static OutboundMedia Media(string mimeType, long size = 1024, string? fileName = "f.bin") => new()
    {
        Url = new Uri("https://r2.example.test/t/abc/f.bin?sig=xyz"),
        MimeType = mimeType,
        SizeBytes = size,
        FileName = fileName,
    };

    [Fact]
    public void Par_defaut_un_canal_ne_gere_que_le_texte_sans_fenetre()
    {
        var capabilities = new ProviderCapabilities();

        Assert.True(capabilities.SupportsOutbound(OutboundMessageType.Text));
        Assert.False(capabilities.SupportsOutbound(OutboundMessageType.Image));
        Assert.False(capabilities.SupportsOutbound(OutboundMessageType.Document));
        Assert.False(capabilities.SupportsReadReceipts);
        Assert.False(capabilities.SupportsTypingIndicator);
        Assert.Null(capabilities.TypingRefreshInterval);
        Assert.Null(capabilities.ReplyWindow);
    }

    [Fact]
    public void Un_texte_dans_la_limite_est_accepte_et_au_dela_refuse()
    {
        var capabilities = Cloud();

        Assert.True(capabilities.CheckOutbound(
            OutboundMessage.CreateText(MessageId, "22997000000", new string('a', 4096))).IsSuccess);

        var tooLong = capabilities.CheckOutbound(
            OutboundMessage.CreateText(MessageId, "22997000000", new string('a', 4097)));

        Assert.True(tooLong.IsFailure);
        Assert.Equal("channels.outbound_text_too_long", tooLong.Error.Code);
    }

    [Fact]
    public void Un_message_structurellement_invalide_renvoie_l_erreur_de_validation()
    {
        var result = Cloud().CheckOutbound(OutboundMessage.CreateText(MessageId, "22997000000", " "));

        Assert.True(result.IsFailure);
        Assert.Equal("channels.invalid_outbound_message", result.Error.Code);
    }

    [Fact]
    public void Un_type_non_supporte_est_refuse()
    {
        var textOnly = new ProviderCapabilities();

        var result = textOnly.CheckOutbound(
            OutboundMessage.CreateImage(MessageId, "22997000000", Media("image/png")));

        Assert.True(result.IsFailure);
        Assert.Equal("channels.unsupported_outbound_type", result.Error.Code);
    }

    [Fact]
    public void Une_image_d_un_type_non_autorise_est_refusee()
    {
        var result = Cloud().CheckOutbound(
            OutboundMessage.CreateImage(MessageId, "22997000000", Media("image/gif")));

        Assert.True(result.IsFailure);
        Assert.Equal("channels.outbound_media_type_not_allowed", result.Error.Code);
    }

    [Theory]
    [InlineData("image/jpeg")]
    [InlineData("IMAGE/PNG")]
    [InlineData("image/jpeg; q=0.9")]
    public void Le_type_MIME_est_compare_sans_casse_ni_parametres(string mimeType)
    {
        var result = Cloud().CheckOutbound(
            OutboundMessage.CreateImage(MessageId, "22997000000", Media(mimeType)));

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Une_image_trop_lourde_est_refusee()
    {
        var capabilities = Cloud();
        var limit = 5L * 1024 * 1024;

        Assert.True(capabilities.CheckOutbound(
            OutboundMessage.CreateImage(MessageId, "22997000000", Media("image/png", limit))).IsSuccess);

        var result = capabilities.CheckOutbound(
            OutboundMessage.CreateImage(MessageId, "22997000000", Media("image/png", limit + 1)));

        Assert.True(result.IsFailure);
        Assert.Equal("channels.outbound_media_too_large", result.Error.Code);
    }

    [Fact]
    public void Un_document_sans_restriction_de_type_est_accepte()
    {
        var result = Cloud().CheckOutbound(
            OutboundMessage.CreateDocument(MessageId, "22997000000", Media("application/pdf", fileName: "devis.pdf")));

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Une_legende_trop_longue_est_refusee()
    {
        var capabilities = Cloud();
        var media = Media("image/png");

        Assert.True(capabilities.CheckOutbound(
            OutboundMessage.CreateImage(MessageId, "22997000000", media, new string('a', 1024))).IsSuccess);

        var result = capabilities.CheckOutbound(
            OutboundMessage.CreateImage(MessageId, "22997000000", media, new string('a', 1025)));

        Assert.True(result.IsFailure);
        Assert.Equal("channels.outbound_caption_too_long", result.Error.Code);
    }

    [Fact]
    public void Sans_fenetre_imposee_la_reponse_est_toujours_permise()
    {
        var wuzapi = new ProviderCapabilities();

        Assert.True(wuzapi.IsWithinReplyWindow(null, Now));
        Assert.True(wuzapi.IsWithinReplyWindow(Now.AddDays(-30), Now));
    }

    [Fact]
    public void La_fenetre_de_24_h_est_inclusive_et_se_ferme_ensuite()
    {
        var capabilities = Cloud();

        Assert.True(capabilities.IsWithinReplyWindow(Now.AddHours(-1), Now));
        Assert.True(capabilities.IsWithinReplyWindow(Now.AddHours(-24), Now));
        Assert.False(capabilities.IsWithinReplyWindow(Now.AddHours(-24).AddSeconds(-1), Now));
    }

    [Fact]
    public void Une_fenetre_imposee_est_fermee_sans_message_du_client()
    {
        Assert.False(Cloud().IsWithinReplyWindow(null, Now));
    }
}
