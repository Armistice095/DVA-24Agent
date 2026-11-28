using System.Net;
using System.Text.Json;
using Agent24.Channels.Contracts.Messages;
using Agent24.Channels.Infrastructure.Wuzapi;
using static Agent24.Channels.Tests.Wuzapi.WuzapiTestKit;

namespace Agent24.Channels.Tests.Wuzapi;

/// <summary>M1.1.3 : envoi de texte, d'image et de document, et traduction des échecs en résultats typés.</summary>
public class WuzapiSendTests
{
    private static readonly Guid MessageId = Guid.Parse("6f1b2c3d-4e5f-4a6b-8c7d-9e0f1a2b3c4d");
    private const string ExpectedWuzapiId = "6F1B2C3D4E5F4A6B8C7D9E0F1A2B3C4D";

    private static OutboundMedia Media(string mime, long size, string? fileName = null) => new()
    {
        Url = new Uri("https://storage.example.test/signed/abc?sig=SECRET-SIG"),
        MimeType = mime,
        SizeBytes = size,
        FileName = fileName,
    };

    private static JsonElement Body(CapturedRequest request) => JsonDocument.Parse(request.Body!).RootElement;

    // ----- Texte -----

    [Fact]
    public async Task Un_texte_part_vers_wuzapi_avec_le_jeton_la_destination_et_l_identifiant_de_dedoublonnage()
    {
        var api = new StubHandler((_, _) => Sent("3EB0SENT"));
        var provider = NewProvider(api);

        var result = await provider.SendAsync(
            OutboundMessage.CreateText(MessageId, "22997000000", "Bonjour !"), NewConnection(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("3EB0SENT", result.ExternalMessageId);

        var request = Assert.Single(api.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(new Uri("http://wuzapi.test:8080/chat/send/text"), request.Uri);
        Assert.Equal(UserToken, request.Token);

        var body = Body(request);
        Assert.Equal("22997000000", body.GetProperty("Phone").GetString());
        Assert.Equal("Bonjour !", body.GetProperty("Body").GetString());
        Assert.Equal(ExpectedWuzapiId, body.GetProperty("Id").GetString());
        Assert.False(body.TryGetProperty("ContextInfo", out _));
    }

    [Fact]
    public async Task Une_reponse_citee_porte_le_contexte_de_citation()
    {
        var api = new StubHandler((_, _) => Sent());

        await NewProvider(api).SendAsync(
            OutboundMessage.CreateText(MessageId, "22997000000", "Oui", replyToExternalMessageId: "3EB0QUOTED"),
            NewConnection(),
            CancellationToken.None);

        var context = Body(Assert.Single(api.Requests)).GetProperty("ContextInfo");
        Assert.Equal("3EB0QUOTED", context.GetProperty("StanzaId").GetString());
        Assert.Equal("22997000000@s.whatsapp.net", context.GetProperty("Participant").GetString());
    }

    [Fact]
    public async Task Sans_identifiant_dans_la_reponse_l_identifiant_envoye_fait_foi()
    {
        var api = new StubHandler((_, _) => Json(HttpStatusCode.OK, """{"code":200,"success":true}"""));

        var result = await NewProvider(api).SendAsync(
            OutboundMessage.CreateText(MessageId, "22997000000", "x"), NewConnection(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(ExpectedWuzapiId, result.ExternalMessageId);
    }

    [Fact]
    public async Task L_adresse_de_l_instance_d_une_connexion_prime_sur_celle_de_la_configuration()
    {
        var api = new StubHandler((_, _) => Sent());
        var connection = NewConnection(secrets: new Dictionary<string, string>
        {
            ["userToken"] = UserToken,
            ["baseUrl"] = "https://wuzapi-du-tenant.example.test/",
        });

        await NewProvider(api).SendAsync(
            OutboundMessage.CreateText(MessageId, "22997000000", "x"), connection, CancellationToken.None);

        Assert.Equal(new Uri("https://wuzapi-du-tenant.example.test/chat/send/text"), Assert.Single(api.Requests).Uri);
    }

    // ----- Médias -----

    [Fact]
    public async Task Une_image_est_telechargee_puis_envoyee_en_base64_avec_sa_legende()
    {
        var bytes = new byte[] { 1, 2, 3, 4, 5 };
        var media = new StubHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) });
        var api = new StubHandler((_, _) => Sent());

        var result = await NewProvider(api, media).SendAsync(
            OutboundMessage.CreateImage(MessageId, "22997000000", Media("image/png", bytes.Length), "Voici la robe"),
            NewConnection(),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var download = Assert.Single(media.Requests);
        Assert.Equal(HttpMethod.Get, download.Method);
        Assert.Equal("https://storage.example.test/signed/abc?sig=SECRET-SIG", download.Uri.ToString());

        var request = Assert.Single(api.Requests);
        Assert.Equal("http://wuzapi.test:8080/chat/send/image", request.Uri.ToString());

        var body = Body(request);
        Assert.Equal("data:image/png;base64," + Convert.ToBase64String(bytes), body.GetProperty("Image").GetString());
        Assert.Equal("Voici la robe", body.GetProperty("Caption").GetString());
        Assert.Equal(ExpectedWuzapiId, body.GetProperty("Id").GetString());
    }

    [Fact]
    public async Task Un_document_envoie_son_nom_de_fichier()
    {
        var media = new StubHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([9, 9, 9]) });
        var api = new StubHandler((_, _) => Sent());

        var result = await NewProvider(api, media).SendAsync(
            OutboundMessage.CreateDocument(MessageId, "22997000000", Media("application/pdf", 3, "facture.pdf")),
            NewConnection(),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var request = Assert.Single(api.Requests);
        Assert.Equal("http://wuzapi.test:8080/chat/send/document", request.Uri.ToString());

        var body = Body(request);
        Assert.Equal("facture.pdf", body.GetProperty("FileName").GetString());
        Assert.StartsWith("data:application/pdf;base64,", body.GetProperty("Document").GetString(), StringComparison.Ordinal);
        Assert.False(body.TryGetProperty("Caption", out _));
    }

    [Fact]
    public async Task Un_media_introuvable_est_un_refus_et_n_appelle_pas_wuzapi()
    {
        var media = new StubHandler((_, _) => new HttpResponseMessage(HttpStatusCode.Forbidden));
        var api = new StubHandler((_, _) => Sent());

        var result = await NewProvider(api, media).SendAsync(
            OutboundMessage.CreateImage(MessageId, "22997000000", Media("image/jpeg", 10)), NewConnection(), CancellationToken.None);

        Assert.Equal(SendFailureKind.Rejected, result.FailureKind);
        Assert.Empty(api.Requests);
    }

    [Fact]
    public async Task Une_panne_du_stockage_de_medias_est_passagere()
    {
        var media = new StubHandler((_, _) => new HttpResponseMessage(HttpStatusCode.BadGateway));

        var result = await NewProvider(media: media).SendAsync(
            OutboundMessage.CreateImage(MessageId, "22997000000", Media("image/jpeg", 10)), NewConnection(), CancellationToken.None);

        Assert.Equal(SendFailureKind.Transient, result.FailureKind);
        Assert.True(result.IsRetryable);
    }

    [Fact]
    public async Task Un_media_plus_gros_que_le_plafond_est_refuse_avant_d_etre_lu_en_entier()
    {
        var media = new StubHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[2_000]) });
        var options = new WuzapiOptions { BaseUrl = BaseUrl, MaxImageBytes = 1_000 };

        var result = await NewProvider(media: media, options: options).SendAsync(
            OutboundMessage.CreateImage(MessageId, "22997000000", Media("image/jpeg", 900)), NewConnection(), CancellationToken.None);

        Assert.Equal(SendFailureKind.Rejected, result.FailureKind);
        Assert.Equal("wuzapi.media_too_large", result.Reason!.Code);
    }

    [Fact]
    public async Task Un_media_vide_est_refuse()
    {
        var media = new StubHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([]) });

        var result = await NewProvider(media: media).SendAsync(
            OutboundMessage.CreateImage(MessageId, "22997000000", Media("image/jpeg", 10)), NewConnection(), CancellationToken.None);

        Assert.Equal("wuzapi.media_empty", result.Reason!.Code);
    }

    // ----- Classement des échecs -----

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, """{"code":401,"error":"unauthorized","success":false}""", SendFailureKind.SessionDisconnected)]
    [InlineData(HttpStatusCode.Forbidden, "", SendFailureKind.SessionDisconnected)]
    [InlineData(HttpStatusCode.InternalServerError, """{"code":500,"error":"no session","success":false}""", SendFailureKind.SessionDisconnected)]
    [InlineData(HttpStatusCode.InternalServerError, """{"error":"client is not connected"}""", SendFailureKind.SessionDisconnected)]
    [InlineData(HttpStatusCode.BadRequest, """{"code":400,"error":"Phone is required","success":false}""", SendFailureKind.Rejected)]
    [InlineData(HttpStatusCode.NotFound, "", SendFailureKind.Rejected)]
    [InlineData(HttpStatusCode.UnprocessableEntity, """{"error":"invalid number"}""", SendFailureKind.Rejected)]
    [InlineData(HttpStatusCode.InternalServerError, """{"error":"timeout waiting for ack"}""", SendFailureKind.Transient)]
    [InlineData(HttpStatusCode.BadGateway, "", SendFailureKind.Transient)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "<html>oups</html>", SendFailureKind.Transient)]
    [InlineData(HttpStatusCode.TooManyRequests, "", SendFailureKind.Transient)]
    [InlineData(HttpStatusCode.RequestTimeout, "", SendFailureKind.Transient)]
    public async Task Les_echecs_de_wuzapi_sont_traduits_en_causes_typees(HttpStatusCode status, string body, SendFailureKind expected)
    {
        var api = new StubHandler((_, _) => Json(status, body));

        var result = await NewProvider(api).SendAsync(
            OutboundMessage.CreateText(MessageId, "22997000000", "x"), NewConnection(), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(expected, result.FailureKind);
        Assert.Equal(expected == SendFailureKind.Transient, result.IsRetryable);
    }

    [Fact]
    public async Task Un_succes_http_qui_annonce_success_false_est_un_echec()
    {
        var api = new StubHandler((_, _) => Json(HttpStatusCode.OK, """{"code":200,"error":"message rejected","success":false}"""));

        var result = await NewProvider(api).SendAsync(
            OutboundMessage.CreateText(MessageId, "22997000000", "x"), NewConnection(), CancellationToken.None);

        Assert.Equal(SendFailureKind.Rejected, result.FailureKind);
    }

    [Fact]
    public async Task Une_erreur_reseau_est_passagere_et_ne_leve_pas()
    {
        var api = new StubHandler((_, _) => throw new HttpRequestException("connexion refusée par wuzapi.test:8080"));

        var result = await NewProvider(api).SendAsync(
            OutboundMessage.CreateText(MessageId, "22997000000", "x"), NewConnection(), CancellationToken.None);

        Assert.Equal(SendFailureKind.Transient, result.FailureKind);
        Assert.DoesNotContain("wuzapi.test", result.Reason!.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Un_delai_depasse_cote_http_est_passager()
    {
        var api = new StubHandler((_, _) => throw new TaskCanceledException("délai"));

        var result = await NewProvider(api).SendAsync(
            OutboundMessage.CreateText(MessageId, "22997000000", "x"), NewConnection(), CancellationToken.None);

        Assert.Equal(SendFailureKind.Transient, result.FailureKind);
    }

    [Fact]
    public async Task L_annulation_voulue_par_l_appelant_se_propage()
    {
        using var cts = new CancellationTokenSource();
        var api = new StubHandler((_, _) =>
        {
            cts.Cancel();
            throw new OperationCanceledException(cts.Token);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => NewProvider(api).SendAsync(
            OutboundMessage.CreateText(MessageId, "22997000000", "x"), NewConnection(), cts.Token));
    }

    // ----- Configuration de la connexion -----

    [Fact]
    public async Task Sans_jeton_la_session_est_consideree_comme_a_coupler()
    {
        var api = new StubHandler((_, _) => Sent());
        var connection = NewConnection(secrets: new Dictionary<string, string> { ["baseUrl"] = BaseUrl });

        var result = await NewProvider(api).SendAsync(
            OutboundMessage.CreateText(MessageId, "22997000000", "x"), connection, CancellationToken.None);

        Assert.Equal(SendFailureKind.SessionDisconnected, result.FailureKind);
        Assert.Empty(api.Requests);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("pas une adresse")]
    [InlineData("ftp://wuzapi.test")]
    [InlineData("file:///etc/passwd")]
    public async Task Une_adresse_d_instance_absente_ou_non_http_est_refusee(string? baseUrl)
    {
        var api = new StubHandler((_, _) => Sent());

        var result = await NewProvider(api, options: new WuzapiOptions { BaseUrl = baseUrl }).SendAsync(
            OutboundMessage.CreateText(MessageId, "22997000000", "x"), NewConnection(), CancellationToken.None);

        Assert.Equal(SendFailureKind.Rejected, result.FailureKind);
        Assert.Equal("wuzapi.base_url_invalid", result.Reason!.Code);
        Assert.Empty(api.Requests);
    }

    [Fact]
    public async Task Des_secrets_illisibles_donnent_un_refus_sans_appel_reseau()
    {
        var healthy = NewConnection();
        var stolen = Agent24.Channels.Domain.ChannelConnection.Create(
            healthy.Id,
            Agent24.Channels.Domain.ChannelType.WhatsAppWuzapi,
            "copie",
            healthy.EncryptedSecrets,
            healthy.EncryptedWebhookSecret,
            Now);
        stolen.AssignTenant(Guid.NewGuid());
        var api = new StubHandler((_, _) => Sent());

        var result = await NewProvider(api).SendAsync(
            OutboundMessage.CreateText(MessageId, "22997000000", "x"), stolen, CancellationToken.None);

        Assert.Equal(SendFailureKind.Rejected, result.FailureKind);
        Assert.Empty(api.Requests);
    }

    [Fact]
    public async Task Un_message_invalide_est_refuse_sans_appel_reseau()
    {
        var api = new StubHandler((_, _) => Sent());
        var invalid = OutboundMessage.CreateText(MessageId, "22997000000", "   ");

        var result = await NewProvider(api).SendAsync(invalid, NewConnection(), CancellationToken.None);

        Assert.Equal(SendFailureKind.Rejected, result.FailureKind);
        Assert.Empty(api.Requests);
    }

    [Fact]
    public async Task Aucun_resultat_d_echec_ne_contient_le_jeton_ni_l_url_signee()
    {
        var media = new StubHandler((_, _) => new HttpResponseMessage(HttpStatusCode.NotFound));
        var api = new StubHandler((_, _) => Json(HttpStatusCode.BadRequest, """{"error":"bad"}"""));
        var provider = NewProvider(api, media);

        var results = new[]
        {
            await provider.SendAsync(OutboundMessage.CreateText(MessageId, "22997000000", "x"), NewConnection(), CancellationToken.None),
            await provider.SendAsync(
                OutboundMessage.CreateImage(MessageId, "22997000000", Media("image/jpeg", 10)), NewConnection(), CancellationToken.None),
        };

        foreach (var result in results)
        {
            Assert.DoesNotContain(UserToken, result.Reason!.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET-SIG", result.Reason.Message, StringComparison.Ordinal);
        }
    }
}
