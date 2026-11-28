using Agent24.Infrastructure.Core.Security;
using Microsoft.Extensions.Options;

namespace Agent24.Channels.Tests;

/// <summary>Protecteur de secrets réel (AES-GCM) avec une clé de test, pour prouver le chiffrement de bout en bout.</summary>
internal static class TestSecretProtection
{
    public static AesGcmSecretProtector Create(string keyId = "test-1", byte seed = 7)
    {
        var options = new SecretProtectionOptions { ActiveKeyId = keyId };
        options.Keys[keyId] = Convert.ToBase64String(
            Enumerable.Range(0, SecretProtectionOptions.KeySizeBytes).Select(i => (byte)(seed + i)).ToArray());

        return new AesGcmSecretProtector(Options.Create(options));
    }
}
