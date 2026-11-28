using System.Security.Cryptography;
using System.Text;

namespace Agent24.Tenancy.Infrastructure.Auth;

/// <summary>
/// Jetons opaques (refresh, réinitialisation) : générés aléatoirement, remis une seule fois à l'utilisateur,
/// et stockés uniquement sous forme de hash SHA-256. Un jeton aléatoire de 256 bits n'a pas besoin d'un hachage lent.
/// </summary>
internal static class TokenHasher
{
    public static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();
}
