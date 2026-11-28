using Agent24.Application.Abstractions.Security;
using Agent24.Channels.Application.Security;
using Agent24.Channels.Domain;

namespace Agent24.Channels.Tests;

/// <summary>M1.1.1 : les secrets d'une connexion sont chiffrés, et liés à leur tenant, leur connexion et leur champ.</summary>
public class ChannelSecretsServiceTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 10, 0, 0, DateTimeKind.Utc);

    private readonly ChannelSecretsService _service = new(TestSecretProtection.Create());

    private static readonly Dictionary<string, string> WuzapiSecrets = new()
    {
        ["userToken"] = "jeton-secret-wuzapi",
        ["baseUrl"] = "https://wuzapi.exemple.test",
    };

    private ChannelConnection NewSealedConnection(Guid tenantId, out Guid connectionId)
    {
        connectionId = Guid.NewGuid();
        var connection = ChannelConnection.Create(
            connectionId,
            ChannelType.WhatsAppWuzapi,
            "WhatsApp boutique",
            _service.SealSecrets(tenantId, connectionId, WuzapiSecrets),
            _service.SealWebhookSecret(tenantId, connectionId, "secret-de-webhook"),
            Now);
        connection.AssignTenant(tenantId);
        return connection;
    }

    [Fact]
    public void Les_secrets_font_l_aller_retour_et_ne_sont_jamais_en_clair()
    {
        var connection = NewSealedConnection(Guid.NewGuid(), out _);

        Assert.DoesNotContain("jeton-secret-wuzapi", connection.EncryptedSecrets, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-de-webhook", connection.EncryptedWebhookSecret, StringComparison.Ordinal);

        var secrets = _service.OpenSecrets(connection);
        Assert.Equal("jeton-secret-wuzapi", secrets["userToken"]);
        Assert.Equal("https://wuzapi.exemple.test", secrets["baseUrl"]);
        Assert.Equal("secret-de-webhook", _service.OpenWebhookSecret(connection));
    }

    [Fact]
    public void Les_secrets_d_un_autre_tenant_sont_illisibles()
    {
        var tenantA = Guid.NewGuid();
        var source = NewSealedConnection(tenantA, out var connectionId);

        // Même ligne, mais portée par un autre tenant : par exemple une copie malveillante du chiffré.
        var stolen = ChannelConnection.Create(
            connectionId, ChannelType.WhatsAppWuzapi, "copie", source.EncryptedSecrets, source.EncryptedWebhookSecret, Now);
        stolen.AssignTenant(Guid.NewGuid());

        Assert.Throws<SecretProtectionException>(() => _service.OpenSecrets(stolen));
        Assert.Throws<SecretProtectionException>(() => _service.OpenWebhookSecret(stolen));
    }

    [Fact]
    public void Les_secrets_d_une_autre_connexion_du_meme_tenant_sont_illisibles()
    {
        var tenant = Guid.NewGuid();
        var source = NewSealedConnection(tenant, out _);

        var copy = ChannelConnection.Create(
            Guid.NewGuid(), ChannelType.WhatsAppWuzapi, "copie", source.EncryptedSecrets, source.EncryptedWebhookSecret, Now);
        copy.AssignTenant(tenant);

        Assert.Throws<SecretProtectionException>(() => _service.OpenSecrets(copy));
    }

    [Fact]
    public void Les_deux_champs_d_une_meme_connexion_ne_sont_pas_interchangeables()
    {
        var tenant = Guid.NewGuid();
        var source = NewSealedConnection(tenant, out var connectionId);

        var swapped = ChannelConnection.Create(
            connectionId, ChannelType.WhatsAppWuzapi, "inverse", source.EncryptedWebhookSecret, source.EncryptedSecrets, Now);
        swapped.AssignTenant(tenant);

        Assert.Throws<SecretProtectionException>(() => _service.OpenSecrets(swapped));
        Assert.Throws<SecretProtectionException>(() => _service.OpenWebhookSecret(swapped));
    }

    [Fact]
    public void Une_connexion_sans_tenant_attribue_est_illisible()
    {
        var tenant = Guid.NewGuid();
        var source = NewSealedConnection(tenant, out var connectionId);

        var unassigned = ChannelConnection.Create(
            connectionId, ChannelType.WhatsAppWuzapi, "sans tenant", source.EncryptedSecrets, source.EncryptedWebhookSecret, Now);

        Assert.Throws<SecretProtectionException>(() => _service.OpenSecrets(unassigned));
    }

    [Fact]
    public void Les_secrets_vides_sont_refuses()
    {
        Assert.Throws<ArgumentException>(() =>
            _service.SealSecrets(Guid.NewGuid(), Guid.NewGuid(), new Dictionary<string, string>()));
        Assert.Throws<ArgumentException>(() => _service.SealWebhookSecret(Guid.NewGuid(), Guid.NewGuid(), " "));
    }

    [Fact]
    public void Le_secret_de_webhook_genere_est_aleatoire_et_utilisable_dans_une_url()
    {
        var first = ChannelSecretsService.GenerateWebhookSecret();
        var second = ChannelSecretsService.GenerateWebhookSecret();

        Assert.NotEqual(first, second);
        Assert.Equal(43, first.Length); // 32 octets en base64url, sans remplissage.
        Assert.All(first, c => Assert.True(char.IsAsciiLetterOrDigit(c) || c is '-' or '_'));
    }
}
