namespace Agent24.Application.Abstractions.Security;

/// <summary>
/// Chiffre et déchiffre les secrets d'un tenant (jetons de canal, clés de fournisseur de paiement…) avant
/// leur stockage en base. Un secret n'est jamais écrit en clair, ni journalisé.
/// </summary>
/// <remarks>
/// Le <c>context</c> est une donnée authentifiée (AAD) : il n'est pas stocké, mais la valeur ne se déchiffre
/// qu'avec le même contexte. Y mettre le tenant, l'objet et le champ (ex. « channels/connection/{tenant}/{id}/secrets »)
/// empêche de recopier un secret chiffré d'un tenant ou d'un champ vers un autre.
/// </remarks>
public interface ISecretProtector
{
    /// <summary>Chiffre <paramref name="plaintext"/>. Deux appels sur la même valeur donnent deux résultats différents.</summary>
    string Protect(string plaintext, string context);

    /// <summary>Déchiffre une valeur produite par <see cref="Protect"/>.</summary>
    /// <exception cref="SecretProtectionException">Valeur illisible, altérée, contexte différent ou clé inconnue.</exception>
    string Unprotect(string protectedValue, string context);

    /// <summary>
    /// Vrai si la valeur n'est pas chiffrée avec la clé active (rotation de clé en cours) :
    /// elle doit être rechiffrée avec <see cref="Protect"/>.
    /// </summary>
    /// <exception cref="SecretProtectionException">Valeur au format inconnu.</exception>
    bool RequiresRotation(string protectedValue);
}

/// <summary>Échec de protection d'un secret. Le message ne contient jamais la valeur du secret.</summary>
public sealed class SecretProtectionException : Exception
{
    public SecretProtectionException(string message)
        : base(message)
    {
    }

    public SecretProtectionException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
