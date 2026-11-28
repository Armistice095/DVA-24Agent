using System.Security.Cryptography;
using System.Text;
using Agent24.Application.Abstractions.Security;
using Microsoft.Extensions.Options;

namespace Agent24.Infrastructure.Core.Security;

/// <summary>
/// Chiffrement applicatif des secrets : AES-256-GCM, nonce aléatoire de 96 bits par valeur, contexte authentifié.
/// Format stocké : <c>v1:{idDeClé}:{base64(nonce | étiquette | chiffré)}</c>. L'identifiant de clé voyage avec la valeur,
/// ce qui rend la rotation possible sans migration de masse.
/// </summary>
/// <remarks>
/// Les clés viennent de <see cref="SecretProtectionOptions"/> (enveloppe : une clé maître par environnement, ADR §12).
/// Brancher plus tard un KMS ou un coffre revient à fournir ces clés autrement : le format stocké ne change pas.
/// </remarks>
public sealed class AesGcmSecretProtector : ISecretProtector
{
    private const string Version = "v1";
    private const char Separator = ':';
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly string _activeKeyId;
    private readonly Dictionary<string, byte[]> _keys;

    public AesGcmSecretProtector(IOptions<SecretProtectionOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var value = options.Value;
        value.EnsureValid();

        _activeKeyId = value.ActiveKeyId;
        _keys = value.Keys.ToDictionary(
            pair => pair.Key,
            pair => Convert.FromBase64String(pair.Value),
            StringComparer.OrdinalIgnoreCase);
    }

    public string Protect(string plaintext, string context)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        ArgumentException.ThrowIfNullOrEmpty(context);

        var plain = Encoding.UTF8.GetBytes(plaintext);
        try
        {
            var payload = new byte[NonceSize + TagSize + plain.Length];
            var nonce = payload.AsSpan(0, NonceSize);
            var tag = payload.AsSpan(NonceSize, TagSize);
            var cipher = payload.AsSpan(NonceSize + TagSize);

            RandomNumberGenerator.Fill(nonce);

            // AesGcm n'est pas garanti thread-safe : une instance par appel (création peu coûteuse).
            using var aes = new AesGcm(_keys[_activeKeyId], TagSize);
            aes.Encrypt(nonce, plain, cipher, tag, Encoding.UTF8.GetBytes(context));

            return $"{Version}{Separator}{_activeKeyId}{Separator}{Convert.ToBase64String(payload)}";
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    public string Unprotect(string protectedValue, string context)
    {
        ArgumentNullException.ThrowIfNull(protectedValue);
        ArgumentException.ThrowIfNullOrEmpty(context);

        var (keyId, payload) = Parse(protectedValue);

        if (!_keys.TryGetValue(keyId, out var key))
        {
            throw new SecretProtectionException(
                $"Secret illisible : la clé « {keyId} » n'est pas configurée (SecretProtection:Keys).");
        }

        var nonce = payload.AsSpan(0, NonceSize);
        var tag = payload.AsSpan(NonceSize, TagSize);
        var cipher = payload.AsSpan(NonceSize + TagSize);
        var plain = new byte[cipher.Length];

        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(nonce, cipher, tag, plain, Encoding.UTF8.GetBytes(context));
            return Encoding.UTF8.GetString(plain);
        }
        catch (CryptographicException ex)
        {
            // Même message pour une valeur altérée et un contexte différent : ne rien révéler de plus.
            throw new SecretProtectionException(
                "Secret illisible : valeur altérée, contexte différent ou mauvaise clé.", ex);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    public bool RequiresRotation(string protectedValue)
    {
        ArgumentNullException.ThrowIfNull(protectedValue);

        var (keyId, _) = Parse(protectedValue);
        return !string.Equals(keyId, _activeKeyId, StringComparison.OrdinalIgnoreCase);
    }

    private static (string KeyId, byte[] Payload) Parse(string protectedValue)
    {
        var parts = protectedValue.Split(Separator);
        if (parts.Length != 3 || parts[0] != Version || !SecretProtectionOptions.IsValidKeyId(parts[1]))
        {
            throw new SecretProtectionException("Secret illisible : format inconnu.");
        }

        byte[] payload;
        try
        {
            payload = Convert.FromBase64String(parts[2]);
        }
        catch (FormatException ex)
        {
            throw new SecretProtectionException("Secret illisible : format inconnu.", ex);
        }

        if (payload.Length < NonceSize + TagSize)
        {
            throw new SecretProtectionException("Secret illisible : valeur tronquée.");
        }

        return (parts[1], payload);
    }
}
