using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text.Json;
using Agent24.Application.Abstractions.Security;
using Agent24.Channels.Domain;

namespace Agent24.Channels.Application.Security;

/// <summary>
/// Chiffre et déchiffre les secrets d'une <see cref="ChannelConnection"/> avec le service de protection des secrets.
/// Chaque valeur est liée à son tenant, à sa connexion et à son champ (donnée authentifiée) : recopier le chiffré
/// d'une ligne vers une autre, ou d'un champ vers l'autre, rend la valeur illisible.
/// </summary>
/// <remarks>
/// Les secrets (jeton d'API Wuzapi, jeton d'accès et secret d'application Meta…) forment un dictionnaire clé-valeur
/// sérialisé en JSON puis chiffré en un seul bloc : chaque type de canal choisit ses clés sans changer le schéma.
/// </remarks>
public sealed class ChannelSecretsService(ISecretProtector protector)
{
    private const int WebhookSecretBytes = 32;

    /// <summary>Génère un secret de webhook aléatoire (256 bits, base64url) à communiquer au fournisseur.</summary>
    public static string GenerateWebhookSecret() =>
        Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(WebhookSecretBytes));

    /// <summary>Chiffre les secrets d'une connexion. À stocker dans <see cref="ChannelConnection.EncryptedSecrets"/>.</summary>
    public string SealSecrets(Guid tenantId, Guid connectionId, IReadOnlyDictionary<string, string> secrets)
    {
        ArgumentNullException.ThrowIfNull(secrets);

        if (secrets.Count == 0)
        {
            throw new ArgumentException("Au moins un secret est requis.", nameof(secrets));
        }

        return protector.Protect(JsonSerializer.Serialize(secrets), SecretsContext(tenantId, connectionId));
    }

    /// <summary>Chiffre le secret de webhook. À stocker dans <see cref="ChannelConnection.EncryptedWebhookSecret"/>.</summary>
    public string SealWebhookSecret(Guid tenantId, Guid connectionId, string webhookSecret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(webhookSecret);

        return protector.Protect(webhookSecret, WebhookSecretContext(tenantId, connectionId));
    }

    /// <summary>Déchiffre les secrets d'une connexion chargée depuis la base (son TenantId est renseigné).</summary>
    /// <exception cref="SecretProtectionException">Valeur illisible ou contenu inattendu.</exception>
    public IReadOnlyDictionary<string, string> OpenSecrets(ChannelConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        var json = protector.Unprotect(connection.EncryptedSecrets, SecretsContext(connection.TenantId, connection.Id));

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json)
                ?? throw new SecretProtectionException("Secrets de canal illisibles : contenu vide.");
        }
        catch (JsonException ex)
        {
            throw new SecretProtectionException("Secrets de canal illisibles : contenu inattendu.", ex);
        }
    }

    /// <summary>Déchiffre le secret de webhook d'une connexion chargée depuis la base.</summary>
    /// <exception cref="SecretProtectionException">Valeur illisible.</exception>
    public string OpenWebhookSecret(ChannelConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        return protector.Unprotect(
            connection.EncryptedWebhookSecret,
            WebhookSecretContext(connection.TenantId, connection.Id));
    }

    private static string SecretsContext(Guid tenantId, Guid connectionId) =>
        $"channels/connection/{tenantId:N}/{connectionId:N}/secrets";

    private static string WebhookSecretContext(Guid tenantId, Guid connectionId) =>
        $"channels/connection/{tenantId:N}/{connectionId:N}/webhook-secret";
}
