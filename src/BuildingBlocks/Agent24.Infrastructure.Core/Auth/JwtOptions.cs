namespace Agent24.Infrastructure.Core.Auth;

/// <summary>
/// Paramètres des jetons d'accès JWT (section « Jwt » de la configuration).
/// Partagés entre l'émission (module Tenancy) et la validation (API), pour qu'ils ne divergent jamais.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    /// <summary>Longueur minimale de la clé de signature (HMAC-SHA256).</summary>
    public const int MinKeyLength = 32;

    public string Issuer { get; set; } = "24Agent";

    public string Audience { get; set; } = "24Agent-api";

    /// <summary>
    /// Clé de signature. Aucune valeur par défaut : en développement elle vient de appsettings.Development.json,
    /// en production de la variable d'environnement <c>Jwt__Key</c>.
    /// </summary>
    public string Key { get; set; } = string.Empty;

    public int AccessTokenMinutes { get; set; } = 30;

    public int RefreshTokenDays { get; set; } = 7;

    /// <summary>Échoue explicitement si la configuration est inutilisable (au lieu de signer avec une clé faible).</summary>
    public void EnsureValid()
    {
        if (string.IsNullOrWhiteSpace(Key) || Key.Length < MinKeyLength)
        {
            throw new InvalidOperationException(
                $"La clé JWT (Jwt:Key) est requise et doit compter au moins {MinKeyLength} caractères. " +
                "En production, la fournir par la variable d'environnement Jwt__Key.");
        }

        if (string.IsNullOrWhiteSpace(Issuer) || string.IsNullOrWhiteSpace(Audience))
        {
            throw new InvalidOperationException("Jwt:Issuer et Jwt:Audience sont requis.");
        }

        if (AccessTokenMinutes <= 0 || RefreshTokenDays <= 0)
        {
            throw new InvalidOperationException("Les durées de vie des jetons (Jwt:AccessTokenMinutes, Jwt:RefreshTokenDays) doivent être positives.");
        }
    }
}
