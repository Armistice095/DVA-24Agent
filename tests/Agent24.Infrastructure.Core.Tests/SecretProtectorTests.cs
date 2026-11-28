using Agent24.Application.Abstractions.Security;
using Agent24.Infrastructure.Core.Security;
using Microsoft.Extensions.Options;

namespace Agent24.Infrastructure.Core.Tests;

/// <summary>M1.1.1 : chiffrement AES-GCM des secrets de tenant (valeurs, contexte, altération, rotation, configuration).</summary>
public class SecretProtectorTests
{
    private const string Context = "channels/connection/tenant-a/connexion-1/secrets";

    private static string NewKey(byte seed) =>
        Convert.ToBase64String(Enumerable.Range(0, SecretProtectionOptions.KeySizeBytes).Select(i => (byte)(seed + i)).ToArray());

    private static AesGcmSecretProtector CreateProtector(string activeKeyId, params (string Id, string Key)[] keys)
    {
        var options = new SecretProtectionOptions { ActiveKeyId = activeKeyId };
        foreach (var (id, key) in keys)
        {
            options.Keys[id] = key;
        }

        return new AesGcmSecretProtector(Options.Create(options));
    }

    private static AesGcmSecretProtector Default() => CreateProtector("k1", ("k1", NewKey(1)));

    [Fact]
    public void Un_secret_chiffre_puis_dechiffre_est_identique()
    {
        var protector = Default();

        var sealedValue = protector.Protect("jeton-wuzapi-123", Context);

        Assert.Equal("jeton-wuzapi-123", protector.Unprotect(sealedValue, Context));
    }

    [Fact]
    public void Le_chiffre_ne_contient_pas_le_secret_en_clair()
    {
        var sealedValue = Default().Protect("jeton-wuzapi-123", Context);

        Assert.DoesNotContain("jeton-wuzapi-123", sealedValue, StringComparison.Ordinal);
        Assert.StartsWith("v1:k1:", sealedValue, StringComparison.Ordinal);
    }

    [Fact]
    public void Deux_chiffrements_de_la_meme_valeur_different()
    {
        var protector = Default();

        Assert.NotEqual(protector.Protect("secret", Context), protector.Protect("secret", Context));
    }

    [Theory]
    [InlineData("")]
    [InlineData("é à ü 日本語 🔐")]
    [InlineData("{\"token\":\"abc\",\"appSecret\":\"def\"}")]
    public void Les_valeurs_particulieres_font_l_aller_retour(string plaintext)
    {
        var protector = Default();

        Assert.Equal(plaintext, protector.Unprotect(protector.Protect(plaintext, Context), Context));
    }

    [Fact]
    public void Un_autre_contexte_rend_la_valeur_illisible()
    {
        var protector = Default();
        var sealedValue = protector.Protect("secret", Context);

        Assert.Throws<SecretProtectionException>(() =>
            protector.Unprotect(sealedValue, "channels/connection/tenant-b/connexion-1/secrets"));
    }

    [Fact]
    public void Une_valeur_alteree_est_refusee()
    {
        var protector = Default();
        var parts = protector.Protect("secret", Context).Split(':');
        var payload = Convert.FromBase64String(parts[2]);
        payload[^1] ^= 0x01;
        var tampered = $"{parts[0]}:{parts[1]}:{Convert.ToBase64String(payload)}";

        Assert.Throws<SecretProtectionException>(() => protector.Unprotect(tampered, Context));
    }

    [Theory]
    [InlineData("")]
    [InlineData("pas-un-secret-chiffre")]
    [InlineData("v2:k1:AAAA")]
    [InlineData("v1:k1")]
    [InlineData("v1:k1:%%%pas-du-base64%%%")]
    [InlineData("v1:k1:AAAA")]
    [InlineData("v1:cle invalide:AAAA")]
    public void Un_format_inconnu_ou_tronque_est_refuse(string value)
    {
        var protector = Default();

        Assert.Throws<SecretProtectionException>(() => protector.Unprotect(value, Context));
        Assert.Throws<SecretProtectionException>(() => protector.RequiresRotation(value));
    }

    [Fact]
    public void Une_cle_inconnue_est_refusee_et_nommee_dans_l_erreur()
    {
        var sealedValue = CreateProtector("k1", ("k1", NewKey(1))).Protect("secret", Context);
        var other = CreateProtector("k2", ("k2", NewKey(50)));

        var exception = Assert.Throws<SecretProtectionException>(() => other.Unprotect(sealedValue, Context));

        Assert.Contains("k1", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Une_mauvaise_cle_sous_le_meme_identifiant_est_refusee()
    {
        var sealedValue = CreateProtector("k1", ("k1", NewKey(1))).Protect("secret", Context);
        var other = CreateProtector("k1", ("k1", NewKey(99)));

        Assert.Throws<SecretProtectionException>(() => other.Unprotect(sealedValue, Context));
    }

    [Fact]
    public void La_rotation_garde_les_anciennes_valeurs_lisibles_et_signale_celles_a_rechiffrer()
    {
        var oldProtector = CreateProtector("k1", ("k1", NewKey(1)));
        var oldValue = oldProtector.Protect("secret", Context);

        // Nouvelle clé active, ancienne conservée pour déchiffrer.
        var rotated = CreateProtector("k2", ("k1", NewKey(1)), ("k2", NewKey(50)));

        Assert.Equal("secret", rotated.Unprotect(oldValue, Context));
        Assert.True(rotated.RequiresRotation(oldValue));

        var newValue = rotated.Protect("secret", Context);

        Assert.StartsWith("v1:k2:", newValue, StringComparison.Ordinal);
        Assert.False(rotated.RequiresRotation(newValue));
        Assert.Equal("secret", rotated.Unprotect(newValue, Context));
    }

    [Fact]
    public void Un_contexte_vide_est_refuse()
    {
        var protector = Default();

        Assert.Throws<ArgumentException>(() => protector.Protect("secret", string.Empty));
        Assert.Throws<ArgumentException>(() => protector.Unprotect("v1:k1:AAAA", string.Empty));
    }

    [Fact]
    public void Plusieurs_threads_chiffrent_sans_collision()
    {
        var protector = Default();

        var values = Enumerable.Range(0, 200).AsParallel()
            .Select(i => protector.Protect($"secret-{i}", Context))
            .ToList();

        Assert.Equal(values.Count, values.Distinct().Count());
        for (var i = 0; i < values.Count; i++)
        {
            Assert.StartsWith("secret-", protector.Unprotect(values[i], Context), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Une_configuration_sans_cle_est_refusee()
    {
        var options = new SecretProtectionOptions { ActiveKeyId = "k1" };

        Assert.Throws<InvalidOperationException>(() => new AesGcmSecretProtector(Options.Create(options)));
    }

    [Fact]
    public void Une_cle_active_absente_de_la_liste_est_refusee()
    {
        Assert.Throws<InvalidOperationException>(() => CreateProtector("k9", ("k1", NewKey(1))));
        Assert.Throws<InvalidOperationException>(() => CreateProtector(string.Empty, ("k1", NewKey(1))));
    }

    [Theory]
    [InlineData("pas du base64 !")]
    [InlineData("AAAA")]
    public void Une_cle_invalide_est_refusee(string key)
    {
        Assert.Throws<InvalidOperationException>(() => CreateProtector("k1", ("k1", key)));
    }

    [Fact]
    public void Un_identifiant_de_cle_avec_separateur_est_refuse()
    {
        Assert.Throws<InvalidOperationException>(() => CreateProtector("k:1", ("k:1", NewKey(1))));
    }
}
