using System.Text;
using System.Text.Json;
using Agent24.Channels.Contracts.Messages;
using static Agent24.Channels.Tests.Wuzapi.WuzapiTestKit;

namespace Agent24.Channels.Tests.Wuzapi;

/// <summary>
/// M1.1.3 : lecture des webhooks Wuzapi. Les charges utiles suivent la structure de whatsmeow (Info, Message) ;
/// elles sont à confirmer contre une capture réelle de l'instance de développement (S-28).
/// </summary>
public class WuzapiWebhookParsingTests
{
    private const string PhoneJid = "22997000000@s.whatsapp.net";

    private static string Info(
        string chat = PhoneJid, string sender = PhoneJid, bool fromMe = false, bool group = false, string id = "3EB0ABC123", string extra = "") =>
        "{\"Chat\":\"" + chat + "\",\"Sender\":\"" + sender + "\",\"IsFromMe\":" + (fromMe ? "true" : "false")
        + ",\"IsGroup\":" + (group ? "true" : "false") + ",\"ID\":\"" + id + "\",\"PushName\":\"Kofi\","
        + "\"Timestamp\":\"2026-11-28T15:00:00+01:00\"" + extra + "}";

    private static string Envelope(string messageJson, string? info = null, string type = "Message", string envelopeExtra = "") =>
        "{\"type\":\"" + type + "\"," + envelopeExtra + "\"event\":{\"Info\":" + (info ?? Info())
        + ",\"Message\":" + messageJson + "}}";

    private static async Task<InboundMessage?> ParseAsync(string body, IEnumerable<KeyValuePair<string, string>>? headers = null) =>
        await NewProvider().ParseWebhookAsync(Webhook(body, headers), NewConnection(), CancellationToken.None);

    [Fact]
    public async Task Un_message_texte_simple_est_lu()
    {
        var message = await ParseAsync(Envelope("""{"conversation":"Bonjour, avez-vous des robes ?"}"""));

        Assert.NotNull(message);
        Assert.Equal(InboundMessageType.Text, message.Type);
        Assert.Equal("Bonjour, avez-vous des robes ?", message.Text);
        Assert.Equal("3EB0ABC123", message.ExternalMessageId);
        Assert.Equal("22997000000", message.SenderId);
        Assert.Equal("Kofi", message.SenderName);
        Assert.Equal(new DateTimeOffset(2026, 11, 28, 14, 0, 0, TimeSpan.Zero), message.SentAt);
        Assert.Equal(TimeSpan.Zero, message.SentAt.Offset);
        Assert.Null(message.Media);
        Assert.True(message.Validate().IsSuccess);
    }

    [Fact]
    public async Task Un_texte_cite_porte_l_identifiant_du_message_cite()
    {
        var message = await ParseAsync(Envelope(
            """{"extendedTextMessage":{"text":"Oui, celle-là","contextInfo":{"stanzaID":"3EB0QUOTED","participant":"22997000000@s.whatsapp.net"}}}"""));

        Assert.NotNull(message);
        Assert.Equal(InboundMessageType.Text, message.Type);
        Assert.Equal("Oui, celle-là", message.Text);
        Assert.Equal("3EB0QUOTED", message.ReplyToExternalMessageId);
    }

    [Fact]
    public async Task Le_suffixe_d_appareil_est_retire_du_numero()
    {
        var message = await ParseAsync(Envelope(
            """{"conversation":"salut"}""", Info(sender: "22997000000:12@s.whatsapp.net")));

        Assert.Equal("22997000000", message!.SenderId);
    }

    [Fact]
    public async Task Une_image_porte_sa_legende_et_une_poignee_de_telechargement()
    {
        var message = await ParseAsync(Envelope(
            """
            {"imageMessage":{"URL":"https://mmg.whatsapp.net/v/t62/abc","directPath":"/v/t62/abc","mediaKey":"S0VZ","mimetype":"image/jpeg",
             "fileLength":48213,"fileSha256":"U0hB","fileEncSha256":"RU5D","caption":"Cette robe est dispo ?"}}
            """));

        Assert.NotNull(message);
        Assert.Equal(InboundMessageType.Image, message.Type);
        Assert.Equal("Cette robe est dispo ?", message.Text);
        Assert.Equal("image/jpeg", message.Media!.MimeType);
        Assert.Equal(48213L, message.Media.SizeBytes);
        Assert.Null(message.Media.DownloadUrl);
        Assert.Null(message.Media.FileName);

        // La poignée contient les champs exigés par /chat/downloadimage.
        using var handle = JsonDocument.Parse(message.Media.ProviderMediaHandle!);
        Assert.Equal("https://mmg.whatsapp.net/v/t62/abc", handle.RootElement.GetProperty("url").GetString());
        Assert.Equal("/v/t62/abc", handle.RootElement.GetProperty("directPath").GetString());
        Assert.Equal("S0VZ", handle.RootElement.GetProperty("mediaKey").GetString());
        Assert.Equal("U0hB", handle.RootElement.GetProperty("fileSha256").GetString());
        Assert.Equal("RU5D", handle.RootElement.GetProperty("fileEncSha256").GetString());
        Assert.Equal(48213, handle.RootElement.GetProperty("fileLength").GetInt64());
    }

    [Fact]
    public async Task Un_document_garde_son_nom_de_fichier()
    {
        var message = await ParseAsync(Envelope(
            """
            {"documentMessage":{"URL":"https://mmg.whatsapp.net/d/1","directPath":"/d/1","mediaKey":"S0VZ","mimetype":"application/pdf",
             "fileName":"devis.pdf","fileLength":"120345"}}
            """));

        Assert.NotNull(message);
        Assert.Equal(InboundMessageType.Document, message.Type);
        Assert.Equal("devis.pdf", message.Media!.FileName);
        Assert.Equal("application/pdf", message.Media.MimeType);
        Assert.Equal(120345L, message.Media.SizeBytes);
    }

    [Fact]
    public async Task Un_document_avec_legende_emballe_par_whatsapp_est_deballe()
    {
        var message = await ParseAsync(Envelope(
            """
            {"documentWithCaptionMessage":{"message":{"documentMessage":{"URL":"https://mmg.whatsapp.net/d/2","directPath":"/d/2",
             "mimetype":"application/pdf","title":"Facture","caption":"Ma facture"}}}}
            """));

        Assert.NotNull(message);
        Assert.Equal(InboundMessageType.Document, message.Type);
        Assert.Equal("Ma facture", message.Text);
        Assert.Equal("Facture", message.Media!.FileName);
    }

    [Fact]
    public async Task Une_note_vocale_est_un_audio_dont_les_parametres_mime_sont_acceptes()
    {
        var message = await ParseAsync(Envelope(
            """{"audioMessage":{"URL":"https://mmg.whatsapp.net/a/1","directPath":"/a/1","mediaKey":"S0VZ","mimetype":"audio/ogg; codecs=opus","fileLength":9120,"PTT":true}}"""));

        Assert.NotNull(message);
        Assert.Equal(InboundMessageType.Audio, message.Type);
        Assert.Equal("audio/ogg; codecs=opus", message.Media!.MimeType);
        Assert.Null(message.Text);
    }

    [Fact]
    public async Task Un_media_sans_aucune_reference_de_telechargement_est_ignore()
    {
        Assert.Null(await ParseAsync(Envelope("""{"imageMessage":{"mimetype":"image/jpeg","caption":"x"}}""")));
    }

    [Fact]
    public async Task Une_adresse_s3_remise_par_wuzapi_devient_l_adresse_de_telechargement()
    {
        var message = await ParseAsync(Envelope(
            """{"imageMessage":{"mimetype":"image/png","fileLength":1000}}""",
            envelopeExtra: "\"s3\":{\"url\":\"https://bucket.example.test/img/1.png\",\"key\":\"img/1.png\"},"));

        Assert.NotNull(message);
        Assert.Equal(new Uri("https://bucket.example.test/img/1.png"), message.Media!.DownloadUrl);
    }

    [Theory]
    [InlineData("videoMessage")]
    [InlineData("stickerMessage")]
    [InlineData("locationMessage")]
    [InlineData("contactMessage")]
    public async Task Les_contenus_non_geres_sont_signales_comme_tels(string kind)
    {
        var message = await ParseAsync(Envelope("{\"" + kind + "\":{\"mimetype\":\"video/mp4\"}}"));

        Assert.NotNull(message);
        Assert.Equal(InboundMessageType.Unsupported, message.Type);
        Assert.Null(message.Media);
        Assert.Null(message.Text);
    }

    [Theory]
    [InlineData("""{"reactionMessage":{"text":"👍"}}""")]
    [InlineData("""{"protocolMessage":{"type":0}}""")]
    [InlineData("""{"senderKeyDistributionMessage":{"groupId":"x"}}""")]
    [InlineData("{}")]
    public async Task Les_reactions_et_messages_de_protocole_sont_ignores(string messageJson)
    {
        Assert.Null(await ParseAsync(Envelope(messageJson)));
    }

    [Fact]
    public async Task Un_message_envoye_depuis_le_telephone_du_proprietaire_est_ignore()
    {
        Assert.Null(await ParseAsync(Envelope("""{"conversation":"écho"}""", Info(fromMe: true))));
    }

    [Fact]
    public async Task Les_groupes_les_statuts_et_les_diffusions_sont_ignores()
    {
        Assert.Null(await ParseAsync(Envelope(
            """{"conversation":"x"}""", Info(chat: "120363000000000000@g.us", group: true))));
        Assert.Null(await ParseAsync(Envelope(
            """{"conversation":"x"}""", Info(chat: "120363000000000000@g.us"))));
        Assert.Null(await ParseAsync(Envelope(
            """{"conversation":"x"}""", Info(chat: "status@broadcast", sender: PhoneJid))));
    }

    [Theory]
    [InlineData("Connected")]
    [InlineData("Disconnected")]
    [InlineData("ReadReceipt")]
    [InlineData("Presence")]
    [InlineData("QR")]
    public async Task Les_evenements_autres_qu_un_message_sont_ignores(string type)
    {
        Assert.Null(await ParseAsync(Envelope("""{"conversation":"x"}""", type: type)));
    }

    [Fact]
    public async Task Un_identifiant_lid_est_remplace_par_le_numero_associe_quand_il_existe()
    {
        var message = await ParseAsync(Envelope(
            """{"conversation":"salut"}""",
            Info(chat: "123456789012345@lid", sender: "123456789012345@lid", extra: ",\"SenderAlt\":\"22997000000@s.whatsapp.net\"")));

        Assert.NotNull(message);
        Assert.Equal("22997000000", message.SenderId);
    }

    [Fact]
    public async Task Un_identifiant_lid_sans_numero_associe_est_ignore_plutot_que_pris_pour_un_numero()
    {
        Assert.Null(await ParseAsync(Envelope(
            """{"conversation":"salut"}""", Info(chat: "123456789012345@lid", sender: "123456789012345@lid"))));
    }

    [Fact]
    public async Task Le_mode_formulaire_de_wuzapi_est_lu_via_le_champ_jsonData()
    {
        var json = Envelope("""{"conversation":"depuis un formulaire"}""");
        var form = $"jsonData={Uri.EscapeDataString(json)}&token=abc&userID=1";

        var message = await ParseAsync(form, [new("Content-Type", "application/x-www-form-urlencoded")]);

        Assert.NotNull(message);
        Assert.Equal("depuis un formulaire", message.Text);
    }

    [Fact]
    public async Task Un_json_dont_la_racine_emballe_l_evenement_dans_jsonData_est_lu()
    {
        var inner = Envelope("""{"conversation":"emballé"}""");
        var outer = JsonSerializer.Serialize(new Dictionary<string, string> { ["jsonData"] = inner, ["userID"] = "1" });

        var message = await ParseAsync(outer, [new("Content-Type", "application/json")]);

        Assert.NotNull(message);
        Assert.Equal("emballé", message.Text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("pas du json")]
    [InlineData("[]")]
    [InlineData("{\"type\":\"Message\"}")]
    [InlineData("{\"type\":\"Message\",\"event\":{\"Info\":{},\"Message\":{}}}")]
    public async Task Un_corps_illisible_ou_incomplet_est_ignore_sans_lever_d_exception(string body)
    {
        Assert.Null(await ParseAsync(body));
    }

    [Fact]
    public async Task Un_message_sans_identifiant_est_ignore()
    {
        Assert.Null(await ParseAsync(Envelope("""{"conversation":"x"}""", Info(id: ""))));
    }

    [Fact]
    public async Task Les_noms_de_proprietes_sont_lus_sans_tenir_compte_de_la_casse()
    {
        const string body = """
            {"Type":"Message","Event":{"info":{"chat":"22997000000@s.whatsapp.net","sender":"22997000000@s.whatsapp.net",
             "isFromMe":false,"isGroup":false,"id":"X1","timestamp":"2026-11-28T14:00:00Z"},"message":{"Conversation":"casse"}}}
            """;

        var message = await ParseAsync(body);

        Assert.NotNull(message);
        Assert.Equal("casse", message.Text);
        Assert.Equal("X1", message.ExternalMessageId);
    }

    [Fact]
    public async Task Sans_horodatage_la_date_de_reception_sert_de_repli()
    {
        const string template = """
            {"type":"Message","event":{"Info":{"Chat":"PHONE","Sender":"PHONE","IsFromMe":false,"IsGroup":false,"ID":"X2"},
             "Message":{"conversation":"sans date"}}}
            """;
        var body = template.Replace("PHONE", PhoneJid, StringComparison.Ordinal);

        var message = await ParseAsync(body);

        Assert.Equal(new DateTimeOffset(2026, 11, 28, 14, 0, 5, TimeSpan.Zero), message!.SentAt);
    }

    [Fact]
    public async Task Le_corps_n_est_pas_modifie_par_la_lecture()
    {
        var bytes = Encoding.UTF8.GetBytes(Envelope("""{"conversation":"x"}"""));
        var webhook = Webhook(Encoding.UTF8.GetString(bytes));

        await NewProvider().ParseWebhookAsync(webhook, NewConnection(), CancellationToken.None);

        Assert.True(webhook.Body.Span.SequenceEqual(bytes));
    }
}
