using Agent24.SharedKernel;

namespace Agent24.Tenancy.Infrastructure.Persistence;

/// <summary>
/// Jeton de rafraîchissement d'une session utilisateur. Seul son hash SHA-256 est stocké :
/// une fuite de la base ne permet pas de rejouer les sessions.
/// </summary>
public sealed class RefreshToken : TenantEntity<Guid>
{
    private RefreshToken(
        Guid id,
        Guid tenantId,
        Guid tenantUserId,
        string tokenHash,
        DateTime expiresAt)
        : base(id)
    {
        AssignTenant(tenantId);
        TenantUserId = tenantUserId;
        TokenHash = tokenHash;
        ExpiresAt = expiresAt;
    }

    private RefreshToken()
    {
    }

    public Guid TenantUserId { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public DateTime ExpiresAt { get; private set; }
    public DateTime? RevokedAt { get; private set; }
    public string? ReplacedByTokenHash { get; private set; }

    public static RefreshToken Create(Guid id, Guid tenantId, Guid tenantUserId, string tokenHash, DateTime expiresAt) =>
        new(id, tenantId, tenantUserId, tokenHash, expiresAt);

    /// <summary>Actif : ni révoqué ni expiré à l'instant donné (l'heure vient du fournisseur d'heure, pas de l'horloge).</summary>
    public bool IsActiveAt(DateTime now) => RevokedAt is null && now < ExpiresAt;
}
