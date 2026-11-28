using System.Text.Json;
using Agent24.Channels.Contracts.Messages;

namespace Agent24.Channels.Tests;

/// <summary>M1.1.2 : règles du message entrant canonique (sans base de données).</summary>
public class InboundMessageTests
{
    private static readonly DateTimeOffset Sent = new(2026, 11, 28, 10, 0, 0, TimeSpan.Zero);

    private static InboundMessage NewText(string? body = "Bonjour") => new()
    {
        ExternalMessageId = "3EB0C767D0F1",
        SenderId = "22997000000",
        Type = InboundMessageType.Text,
        Text = body,
        SentAt = Sent,
    };

    private static InboundMessage NewMedia(InboundMessageType type, InboundMedia? media, string? caption = null) => new()
    {
        ExternalMessageId = "3EB0C767D0F2",
        SenderId = "22997000000",
        Type = type,
        Text = caption,
        Media = media,
        SentAt = Sent,
    };

    private static InboundMedia ValidMedia(string mimeType = "image/jpeg") => new()
    {
        MimeType = mimeType,
        SizeBytes = 2048,
        ProviderMediaHandle = "{\"directPath\":\"/v/t62\"}",
    };

    [Fact]
    public void Un_message_texte_valide_est_accepte()
    {
        Assert.True(NewText().Validate().IsSuccess);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Un_texte_sans_corps_est_refuse(string? body)
    {
        var result = NewText(body).Validate();

        Assert.True(result.IsFailure);
        Assert.Equal("channels.invalid_inbound_message", result.Error.Code);
    }

    [Fact]
    public void Un_texte_ne_porte_pas_de_media()
    {
        var message = NewText() with { Media = ValidMedia() };

        Assert.True(message.Validate().IsFailure);
    }

    [Fact]
    public void Une_image_avec_media_et_legende_est_acceptee()
    {
        var message = NewMedia(InboundMessageType.Image, ValidMedia(), caption: "Voici le modèle");

        Assert.True(message.Validate().IsSuccess);
    }

    [Theory]
    [InlineData(InboundMessageType.Image)]
    [InlineData(InboundMessageType.Document)]
    [InlineData(InboundMessageType.Audio)]
    public void Un_type_media_sans_media_est_refuse(InboundMessageType type)
    {
        Assert.True(NewMedia(type, media: null).Validate().IsFailure);
    }

    [Fact]
    public void Une_note_vocale_avec_parametres_de_codec_est_acceptee()
    {
        var message = NewMedia(InboundMessageType.Audio, ValidMedia("audio/ogg; codecs=opus"));

        Assert.True(message.Validate().IsSuccess);
    }

    [Fact]
    public void Un_contenu_non_gere_est_accepte_sans_media()
    {
        var message = NewMedia(InboundMessageType.Unsupported, media: null, caption: "[sticker]");

        Assert.True(message.Validate().IsSuccess);
    }

    [Fact]
    public void Un_contenu_non_gere_ne_porte_pas_de_media()
    {
        var message = NewMedia(InboundMessageType.Unsupported, ValidMedia());

        Assert.True(message.Validate().IsFailure);
    }

    [Theory]
    [InlineData("")]
    [InlineData("jpeg")]
    [InlineData("image/")]
    [InlineData("/png")]
    [InlineData("a/b/c")]
    [InlineData("image /jpeg")]
    public void Un_type_MIME_mal_forme_est_refuse(string mimeType)
    {
        var message = NewMedia(InboundMessageType.Image, ValidMedia(mimeType));

        Assert.True(message.Validate().IsFailure);
    }

    [Fact]
    public void Un_media_sans_adresse_ni_poignee_est_refuse()
    {
        var media = new InboundMedia { MimeType = "image/png" };

        Assert.True(NewMedia(InboundMessageType.Image, media).Validate().IsFailure);
    }

    [Fact]
    public void Un_media_avec_adresse_seule_est_accepte()
    {
        var media = new InboundMedia { MimeType = "image/png", DownloadUrl = new Uri("https://cdn.example.test/m/1") };

        Assert.True(NewMedia(InboundMessageType.Image, media).Validate().IsSuccess);
    }

    [Theory]
    [InlineData("ftp://cdn.example.test/m/1")]
    [InlineData("file:///etc/passwd")]
    public void Une_adresse_de_media_qui_n_est_pas_http_est_refusee(string url)
    {
        var media = new InboundMedia { MimeType = "image/png", DownloadUrl = new Uri(url) };

        Assert.True(NewMedia(InboundMessageType.Image, media).Validate().IsFailure);
    }

    [Fact]
    public void Une_adresse_de_media_relative_est_refusee()
    {
        var media = new InboundMedia { MimeType = "image/png", DownloadUrl = new Uri("/m/1", UriKind.Relative) };

        Assert.True(NewMedia(InboundMessageType.Image, media).Validate().IsFailure);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Une_taille_de_media_non_positive_est_refusee(long size)
    {
        var media = ValidMedia() with { SizeBytes = size };

        Assert.True(NewMedia(InboundMessageType.Image, media).Validate().IsFailure);
    }

    [Fact]
    public void Les_identifiants_sont_requis_et_bornes()
    {
        Assert.True((NewText() with { ExternalMessageId = " " }).Validate().IsFailure);
        Assert.True((NewText() with { SenderId = "" }).Validate().IsFailure);
        Assert.True((NewText() with { ExternalMessageId = new string('x', InboundMessage.IdMaxLength + 1) }).Validate().IsFailure);
        Assert.True((NewText() with { SenderId = new string('9', InboundMessage.IdMaxLength + 1) }).Validate().IsFailure);
        Assert.True((NewText() with { ReplyToExternalMessageId = " " }).Validate().IsFailure);
        Assert.True((NewText() with { SenderName = new string('n', InboundMessage.NameMaxLength + 1) }).Validate().IsFailure);
    }

    [Fact]
    public void Un_type_inconnu_est_refuse()
    {
        Assert.True((NewText() with { Type = (InboundMessageType)99 }).Validate().IsFailure);
    }

    [Fact]
    public void L_horodatage_doit_etre_renseigne_et_en_UTC()
    {
        Assert.True((NewText() with { SentAt = default }).Validate().IsFailure);
        Assert.True((NewText() with { SentAt = new DateTimeOffset(2026, 11, 28, 11, 0, 0, TimeSpan.FromHours(1)) }).Validate().IsFailure);
    }

    [Fact]
    public void Un_message_survit_a_un_aller_retour_JSON()
    {
        var message = NewMedia(
            InboundMessageType.Document,
            new InboundMedia
            {
                MimeType = "application/pdf",
                FileName = "devis.pdf",
                SizeBytes = 51_200,
                DownloadUrl = new Uri("https://cdn.example.test/m/42"),
                ProviderMediaHandle = "h-42",
            },
            caption: "Mon devis") with
        {
            SenderName = "Aïcha",
            ReplyToExternalMessageId = "3EB0AAAA",
        };

        var json = JsonSerializer.Serialize(message);
        var copy = JsonSerializer.Deserialize<InboundMessage>(json);

        Assert.Equal(message, copy);
        Assert.True(copy!.Validate().IsSuccess);
    }
}
