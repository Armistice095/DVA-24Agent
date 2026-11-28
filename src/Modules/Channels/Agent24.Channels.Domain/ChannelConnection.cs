using Agent24.SharedKernel;

namespace Agent24.Channels.Domain;

/// <summary>
/// Connexion d'un tenant à un canal de messagerie (un numéro WhatsApp, une page Messenger, une boîte e-mail).
/// Racine d'agrégat multi-tenant.
/// </summary>
/// <remarks>
/// Le domaine ne voit jamais un secret en clair : <see cref="EncryptedSecrets"/> et <see cref="EncryptedWebhookSecret"/>
/// sont des valeurs déjà chiffrées par le service de protection des secrets (couche Application).
/// </remarks>
public sealed class ChannelConnection : TenantAggregateRoot<Guid>
{
    public const int NameMaxLength = 200;
    public const int ExternalIdMaxLength = 200;

    private ChannelConnection(
        Guid id,
        ChannelType type,
        string name,
        string encryptedSecrets,
        string encryptedWebhookSecret,
        DateTime utcNow)
        : base(id)
    {
        Type = type;
        Name = name;
        EncryptedSecrets = encryptedSecrets;
        EncryptedWebhookSecret = encryptedWebhookSecret;
        SessionState = ChannelSessionState.Pending;
        SessionStateChangedAt = utcNow;
        IsActive = true;
        CreatedAt = utcNow;
    }

    /// <summary>Constructeur réservé à l'ORM.</summary>
    private ChannelConnection()
    {
    }

    public ChannelType Type { get; private set; }

    /// <summary>Libellé affiché dans la console (ex. « WhatsApp boutique »).</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>
    /// Identifiant chez le fournisseur (numéro WhatsApp, identifiant de page…). Inconnu tant que la session n'est pas couplée.
    /// Unique par tenant et par type de canal quand il est renseigné.
    /// </summary>
    public string? ExternalId { get; private set; }

    public ChannelSessionState SessionState { get; private set; }

    public DateTime SessionStateChangedAt { get; private set; }

    /// <summary>Secrets du fournisseur (jetons d'API…), chiffrés. Voir <c>ChannelSecretsService</c>.</summary>
    public string EncryptedSecrets { get; private set; } = string.Empty;

    /// <summary>Secret de vérification des webhooks entrants, chiffré.</summary>
    public string EncryptedWebhookSecret { get; private set; } = string.Empty;

    /// <summary>Une connexion désactivée n'envoie ni ne reçoit, mais reste en base (historique).</summary>
    public bool IsActive { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime? UpdatedAt { get; private set; }

    public static ChannelConnection Create(
        Guid id,
        ChannelType type,
        string name,
        string encryptedSecrets,
        string encryptedWebhookSecret,
        DateTime utcNow)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("L'identifiant de la connexion est requis.", nameof(id));
        }

        if (!Enum.IsDefined(type))
        {
            throw new ArgumentException($"Type de canal inconnu : {type}.", nameof(type));
        }

        RequireUtc(utcNow);

        return new ChannelConnection(
            id,
            type,
            NormalizeName(name),
            RequireValue(encryptedSecrets, "Les secrets chiffrés sont requis.", nameof(encryptedSecrets)),
            RequireValue(encryptedWebhookSecret, "Le secret de webhook chiffré est requis.", nameof(encryptedWebhookSecret)),
            utcNow);
    }

    public void Rename(string name, DateTime utcNow)
    {
        RequireUtc(utcNow);

        Name = NormalizeName(name);
        UpdatedAt = utcNow;
    }

    /// <summary>Remplace les secrets du fournisseur (nouveau jeton). La valeur doit déjà être chiffrée.</summary>
    public void ReplaceSecrets(string encryptedSecrets, DateTime utcNow)
    {
        RequireUtc(utcNow);

        EncryptedSecrets = RequireValue(encryptedSecrets, "Les secrets chiffrés sont requis.", nameof(encryptedSecrets));
        UpdatedAt = utcNow;
    }

    /// <summary>Remplace le secret de webhook (rotation). La valeur doit déjà être chiffrée.</summary>
    public void ReplaceWebhookSecret(string encryptedWebhookSecret, DateTime utcNow)
    {
        RequireUtc(utcNow);

        EncryptedWebhookSecret = RequireValue(encryptedWebhookSecret, "Le secret de webhook chiffré est requis.", nameof(encryptedWebhookSecret));
        UpdatedAt = utcNow;
    }

    /// <summary>
    /// Session active. <paramref name="externalId"/> est l'identifiant révélé par le couplage (numéro WhatsApp) ;
    /// sans valeur, l'identifiant déjà connu est conservé. Sans effet si la connexion est déjà couplée.
    /// </summary>
    public void MarkConnected(string? externalId, DateTime utcNow)
    {
        RequireUtc(utcNow);

        if (!string.IsNullOrWhiteSpace(externalId))
        {
            var trimmed = externalId.Trim();
            if (trimmed.Length > ExternalIdMaxLength)
            {
                throw new ArgumentException(
                    $"L'identifiant externe ne peut pas dépasser {ExternalIdMaxLength} caractères.", nameof(externalId));
            }

            if (!string.Equals(ExternalId, trimmed, StringComparison.Ordinal))
            {
                ExternalId = trimmed;
                UpdatedAt = utcNow;
            }
        }

        ChangeSessionState(ChannelSessionState.Connected, utcNow);
    }

    /// <summary>Session perdue : un nouveau couplage est nécessaire. Sans effet si déjà déconnectée.</summary>
    public void MarkDisconnected(DateTime utcNow)
    {
        RequireUtc(utcNow);

        ChangeSessionState(ChannelSessionState.Disconnected, utcNow);
    }

    public void Deactivate(DateTime utcNow)
    {
        RequireUtc(utcNow);

        if (IsActive)
        {
            IsActive = false;
            UpdatedAt = utcNow;
        }
    }

    public void Activate(DateTime utcNow)
    {
        RequireUtc(utcNow);

        if (!IsActive)
        {
            IsActive = true;
            UpdatedAt = utcNow;
        }
    }

    private void ChangeSessionState(ChannelSessionState state, DateTime utcNow)
    {
        if (SessionState == state)
        {
            return;
        }

        SessionState = state;
        SessionStateChangedAt = utcNow;
        UpdatedAt = utcNow;
    }

    private static string NormalizeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Le nom de la connexion est requis.", nameof(name));
        }

        var trimmed = name.Trim();
        if (trimmed.Length > NameMaxLength)
        {
            throw new ArgumentException($"Le nom de la connexion ne peut pas dépasser {NameMaxLength} caractères.", nameof(name));
        }

        return trimmed;
    }

    private static string RequireValue(string value, string message, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException(message, parameterName);
        }

        return value;
    }

    private static void RequireUtc(DateTime utcNow)
    {
        if (utcNow.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("L'horodatage doit être en UTC.", nameof(utcNow));
        }
    }
}
