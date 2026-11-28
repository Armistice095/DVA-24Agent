using System.Security.Cryptography;

namespace Agent24.Infrastructure.Core.Security;

/// <summary>
/// Clés de chiffrement des secrets de tenant (section « SecretProtection » de la configuration).
/// Plusieurs clés peuvent coexister : la clé active chiffre, toutes servent à déchiffrer. C'est ce qui permet
/// la rotation : ajouter une clé, la rendre active, rechiffrer les valeurs (<c>RequiresRotation</c>), puis retirer l'ancienne.
/// </summary>
public sealed class SecretProtectionOptions
{
    public const string SectionName = "SecretProtection";

    /// <summary>Taille d'une clé AES-256, en octets.</summary>
    public const int KeySizeBytes = 32;

    /// <summary>Longueur maximale d'un identifiant de clé.</summary>
    public const int MaxKeyIdLength = 32;

    /// <summary>Identifiant de la clé qui chiffre les nouvelles valeurs.</summary>
    public string ActiveKeyId { get; set; } = string.Empty;

    /// <summary>
    /// Clés AES-256 : identifiant vers clé encodée en base64 (32 octets). Aucune valeur par défaut : en développement
    /// elles viennent de appsettings.Development.json, en production de variables d'environnement
    /// (<c>SecretProtection__Keys__prod-1</c>) ou d'un gestionnaire de secrets. Générer une clé : <c>openssl rand -base64 32</c>.
    /// </summary>
    public Dictionary<string, string> Keys { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Échoue explicitement si la configuration est inutilisable (au lieu de chiffrer avec une clé faible).</summary>
    public void EnsureValid()
    {
        if (Keys.Count == 0)
        {
            throw new InvalidOperationException(
                "Aucune clé de chiffrement des secrets (SecretProtection:Keys). " +
                "En production, les fournir par variables d'environnement (SecretProtection__Keys__<id>).");
        }

        if (string.IsNullOrWhiteSpace(ActiveKeyId) || !Keys.ContainsKey(ActiveKeyId))
        {
            throw new InvalidOperationException(
                "SecretProtection:ActiveKeyId est requis et doit désigner l'une des clés de SecretProtection:Keys.");
        }

        foreach (var (id, value) in Keys)
        {
            if (!IsValidKeyId(id))
            {
                throw new InvalidOperationException(
                    $"Identifiant de clé invalide « {id} » : 1 à {MaxKeyIdLength} lettres, chiffres, tirets ou soulignés.");
            }

            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(value);
            }
            catch (FormatException)
            {
                throw new InvalidOperationException($"La clé « {id} » n'est pas en base64.");
            }

            var length = bytes.Length;
            CryptographicOperations.ZeroMemory(bytes);

            if (length != KeySizeBytes)
            {
                throw new InvalidOperationException(
                    $"La clé « {id} » doit faire {KeySizeBytes} octets (AES-256) ; elle en fait {length}.");
            }
        }
    }

    internal static bool IsValidKeyId(string id) =>
        id.Length is >= 1 and <= MaxKeyIdLength
        && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}
