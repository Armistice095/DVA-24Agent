using System.Text.Json;
using Agent24.Channels.Contracts.Messages;

namespace Agent24.Channels.Tests;

/// <summary>M1.1.2 : règles du message sortant canonique (sans base de données).</summary>
public class OutboundMessageTests
{
    private static readonly Guid MessageId = Guid.Parse("7d2b1d7e-5c3a-4f43-9a55-0c1f4e0f2a11");

    private static OutboundMedia NewMedia(string? fileName = "devis.pdf", string mimeType = "application/pdf") => new()
    {
        Url = new Uri("https://r2.example.test/t/abc/devis.pdf?sig=xyz"),
        MimeType = mimeType,
        SizeBytes = 51_200,
        FileName = fileName,
    };

    [Fact]
    public void Un_texte_valide_est_accepte()
    {
        var message = OutboundMessage.CreateText(MessageId, "22997000000", "Bonjour !", replyToExternalMessageId: "3EB0AAAA");

        Assert.Equal(OutboundMessageType.Text, message.Type);
        Assert.True(message.Validate().IsSuccess);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Un_texte_sans_corps_est_refuse(string? body)
    {
        var message = OutboundMessage.CreateText(MessageId, "22997000000", body!);

        var result = message.Validate();

        Assert.True(result.IsFailure);
        Assert.Equal("channels.invalid_outbound_message", result.Error.Code);
    }

    [Fact]
    public void Un_texte_ne_porte_pas_de_media()
    {
        var message = OutboundMessage.CreateText(MessageId, "22997000000", "Bonjour") with { Media = NewMedia() };

        Assert.True(message.Validate().IsFailure);
    }

    [Fact]
    public void Une_image_avec_legende_est_acceptee_sans_nom_de_fichier()
    {
        var message = OutboundMessage.CreateImage(MessageId, "22997000000", NewMedia(fileName: null, mimeType: "image/png"), "Le modèle");

        Assert.Equal(OutboundMessageType.Image, message.Type);
        Assert.True(message.Validate().IsSuccess);
    }

    [Fact]
    public void Un_document_exige_un_nom_de_fichier()
    {
        var sansNom = OutboundMessage.CreateDocument(MessageId, "22997000000", NewMedia(fileName: " "));
        var avecNom = OutboundMessage.CreateDocument(MessageId, "22997000000", NewMedia());

        Assert.True(sansNom.Validate().IsFailure);
        Assert.True(avecNom.Validate().IsSuccess);
    }

    [Fact]
    public void Un_message_media_sans_media_est_refuse()
    {
        var message = OutboundMessage.CreateText(MessageId, "22997000000", "x") with { Type = OutboundMessageType.Image, Text = null };

        Assert.True(message.Validate().IsFailure);
    }

    [Theory]
    [InlineData("http://r2.example.test/devis.pdf")]
    [InlineData("ftp://r2.example.test/devis.pdf")]
    public void L_adresse_du_media_doit_etre_en_https(string url)
    {
        var media = NewMedia() with { Url = new Uri(url) };

        Assert.True(OutboundMessage.CreateDocument(MessageId, "22997000000", media).Validate().IsFailure);
    }

    [Fact]
    public void L_adresse_du_media_ne_peut_pas_etre_relative()
    {
        var media = NewMedia() with { Url = new Uri("/devis.pdf", UriKind.Relative) };

        Assert.True(OutboundMessage.CreateDocument(MessageId, "22997000000", media).Validate().IsFailure);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Une_taille_non_positive_est_refusee(long size)
    {
        var media = NewMedia() with { SizeBytes = size };

        Assert.True(OutboundMessage.CreateDocument(MessageId, "22997000000", media).Validate().IsFailure);
    }

    [Fact]
    public void Un_type_MIME_mal_forme_est_refuse()
    {
        var media = NewMedia(mimeType: "pdf");

        Assert.True(OutboundMessage.CreateDocument(MessageId, "22997000000", media).Validate().IsFailure);
    }

    [Fact]
    public void L_identifiant_et_le_destinataire_sont_requis()
    {
        Assert.True(OutboundMessage.CreateText(Guid.Empty, "22997000000", "x").Validate().IsFailure);
        Assert.True(OutboundMessage.CreateText(MessageId, " ", "x").Validate().IsFailure);
        Assert.True(OutboundMessage.CreateText(MessageId, new string('9', OutboundMessage.IdMaxLength + 1), "x").Validate().IsFailure);
        Assert.True(OutboundMessage.CreateText(MessageId, "22997000000", "x", replyToExternalMessageId: " ").Validate().IsFailure);
    }

    [Fact]
    public void Un_type_inconnu_est_refuse()
    {
        var message = OutboundMessage.CreateText(MessageId, "22997000000", "x") with { Type = (OutboundMessageType)99 };

        Assert.True(message.Validate().IsFailure);
    }

    [Fact]
    public void Un_message_survit_a_un_aller_retour_JSON()
    {
        var message = OutboundMessage.CreateDocument(MessageId, "22997000000", NewMedia(), "Votre devis");

        var json = JsonSerializer.Serialize(message);
        var copy = JsonSerializer.Deserialize<OutboundMessage>(json);

        Assert.Equal(message, copy);
        Assert.True(copy!.Validate().IsSuccess);
    }
}
