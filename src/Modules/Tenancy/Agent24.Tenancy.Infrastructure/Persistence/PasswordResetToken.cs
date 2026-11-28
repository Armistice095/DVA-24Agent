using Agent24.SharedKernel;

namespace Agent24.Tenancy.Infrastructure.Persistence;

/// <summary>Jeton de réinitialisation de mot de passe à usage unique. Seul son hash SHA-256 est stocké.</summary>
public sealed class PasswordResetToken : TenantEntity<Guid>
{
    private PasswordResetToken(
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

    private PasswordResetToken()
    {
    }

    public Guid TenantUserId { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public DateTime ExpiresAt { get; private set; }
    public DateTime? UsedAt { get; private set; }

    public static PasswordResetToken Create(Guid id, Guid tenantId, Guid tenantUserId, string tokenHash, DateTime expiresAt) =>
        new(id, tenantId, tenantUserId, tokenHash, expiresAt);

    /// <summary>Actif : non utilisé et non expiré à l'instant donné.</summary>
    public bool IsActiveAt(DateTime now) => UsedAt is null && now < ExpiresAt;
}
