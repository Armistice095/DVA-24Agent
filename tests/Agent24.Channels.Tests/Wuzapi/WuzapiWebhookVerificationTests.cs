using System.Security.Cryptography;
using System.Text;
using static Agent24.Channels.Tests.Wuzapi.WuzapiTestKit;

namespace Agent24.Channels.Tests.Wuzapi;

/// <summary>M1.1.3 : authenticité des webhooks (signature HMAC ou secret d'URL, comparaison en temps constant).</summary>
public class WuzapiWebhookVerificationTests
{
    private const string Body = """{"type":"Message","event":{"Info":{},"Message":{}}}""";

    private static string Hmac(string body, string secret) =>
        Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(body))).ToLowerInvariant();

    private static bool Verify(
        IEnumerable<KeyValuePair<string, string>>? headers = null,
        IEnumerable<KeyValuePair<string, string>>? query = null,
        string body = Body,
        string webhookSecret = WebhookSecret) =>
        NewProvider().VerifyWebhook(Webhook(body, headers, query), NewConnection(webhookSecret: webhookSecret));

    [Fact]
    public void Une_signature_hmac_hexadecimale_valide_est_acceptee()
    {
        Assert.True(Verify(headers: [new("x-hmac-signature", Hmac(Body, WebhookSecret))]));
    }

    [Fact]
    public void Le_nom_de_l_en_tete_et_la_casse_hexadecimale_sont_sans_importance()
    {
        Assert.True(Verify(headers: [new("X-HMAC-Signature", Hmac(Body, WebhookSecret).ToUpperInvariant())]));
    }

    [Fact]
    public void Une_signature_hmac_en_base64_ou_prefixee_est_acceptee()
    {
        var raw = HMACSHA256.HashData(Encoding.UTF8.GetBytes(WebhookSecret), Encoding.UTF8.GetBytes(Body));

        Assert.True(Verify(headers: [new("x-hmac-signature", Convert.ToBase64String(raw))]));
        Assert.True(Verify(headers: [new("x-hmac-signature", "sha256=" + Convert.ToHexString(raw))]));
    }

    [Fact]
    public void Une_signature_calculee_avec_un_autre_secret_est_refusee()
    {
        Assert.False(Verify(headers: [new("x-hmac-signature", Hmac(Body, "un-autre-secret-de-longueur-suffisante"))]));
    }

    [Fact]
    public void Un_corps_modifie_apres_signature_est_refuse()
    {
        var signature = Hmac(Body, WebhookSecret);

        Assert.False(Verify(headers: [new("x-hmac-signature", signature)], body: Body.Replace("Message", "Messagf", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("pas-hexadecimal-ni-base64!!")]
    [InlineData("00")]
    public void Une_signature_mal_formee_est_refusee_sans_exception(string signature)
    {
        Assert.False(Verify(headers: [new("x-hmac-signature", signature)]));
    }

    [Fact]
    public void Une_signature_fausse_n_est_pas_rattrapee_par_un_secret_d_url_correct()
    {
        Assert.False(Verify(
            headers: [new("x-hmac-signature", Hmac(Body, "un-autre-secret-de-longueur-suffisante"))],
            query: [new(Agent24.Channels.Infrastructure.Wuzapi.WuzapiChannelProvider.WebhookSecretQueryName, WebhookSecret)]));
    }

    [Fact]
    public void Le_secret_d_url_correct_est_accepte_sans_signature()
    {
        Assert.True(Verify(query: [new("secret", WebhookSecret)]));
    }

    [Fact]
    public void Un_secret_d_url_faux_ou_absent_est_refuse()
    {
        Assert.False(Verify(query: [new("secret", WebhookSecret + "x")]));
        Assert.False(Verify(query: [new("secret", "")]));
        Assert.False(Verify());
    }

    [Fact]
    public void Le_secret_d_un_autre_tenant_ne_valide_rien()
    {
        var provider = NewProvider();
        var connectionA = NewConnection(webhookSecret: "secret-du-tenant-a-0123456789-0123456789");
        var connectionB = NewConnection(webhookSecret: "secret-du-tenant-b-0123456789-0123456789");

        var webhook = Webhook(Body, query: [new("secret", "secret-du-tenant-a-0123456789-0123456789")]);

        Assert.True(provider.VerifyWebhook(webhook, connectionA));
        Assert.False(provider.VerifyWebhook(webhook, connectionB));
    }

    [Fact]
    public void Un_secret_de_webhook_illisible_refuse_la_requete_au_lieu_de_la_laisser_passer()
    {
        var healthy = NewConnection();

        // Même chiffré, autre tenant : le contexte authentifié ne correspond plus, le secret est illisible.
        var stolen = Agent24.Channels.Domain.ChannelConnection.Create(
            healthy.Id,
            Agent24.Channels.Domain.ChannelType.WhatsAppWuzapi,
            "copie",
            healthy.EncryptedSecrets,
            healthy.EncryptedWebhookSecret,
            Now);
        stolen.AssignTenant(Guid.NewGuid());

        Assert.False(NewProvider().VerifyWebhook(Webhook(Body, query: [new("secret", WebhookSecret)]), stolen));
    }
}
