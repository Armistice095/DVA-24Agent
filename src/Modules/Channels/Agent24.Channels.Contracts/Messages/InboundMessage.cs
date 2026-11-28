using Agent24.SharedKernel;

namespace Agent24.Channels.Contracts.Messages;

/// <summary>
/// Nature du contenu d'un message entrant, indépendante du canal.
/// Les valeurs numériques peuvent être stockées ou transmises : ne jamais les renuméroter.
/// </summary>
public enum InboundMessageType
{
    Text = 1,

    Image = 2,

    Document = 3,

    /// <summary>Note vocale ou fichier audio. Stocké, non transcrit en MVP (FR-204).</summary>
    Audio = 4,

    /// <summary>
    /// Contenu reçu mais non géré (vidéo, sticker, position, contact…) : il est enregistré,
    /// et l'agent répond poliment qu'il ne le traite pas.
    /// </summary>
    Unsupported = 5,
}

/// <summary>Référence au média d'un message entrant. Le téléchargement est fait plus tard (M1.3.3).</summary>
public sealed record InboundMedia
{
    /// <summary>Type MIME annoncé par le canal (non fiable : il est revérifié au téléchargement).</summary>
    public required string MimeType { get; init; }

    public string? FileName { get; init; }

    /// <summary>Taille annoncée par le canal, en octets, si elle est connue.</summary>
    public long? SizeBytes { get; init; }

    /// <summary>Adresse de téléchargement directe, si le canal en fournit une. Peut contenir un jeton : ne jamais la journaliser.</summary>
    public Uri? DownloadUrl { get; init; }

    /// <summary>
    /// Poignée opaque propre au fournisseur (identifiant de média Meta, champs de déchiffrement Wuzapi…).
    /// Seul l'adaptateur qui l'a produite sait la lire. Peut contenir un secret : ne jamais la journaliser.
    /// </summary>
    public string? ProviderMediaHandle { get; init; }
}

/// <summary>
/// Message d'un client, normalisé par l'adaptateur de canal (voir <c>IChannelProvider.ParseWebhookAsync</c>).
/// Enregistrement simple et sérialisable : il traverse le broker. Appeler <see cref="Validate"/> avant de s'en servir.
/// </summary>
public sealed record InboundMessage
{
    public const int IdMaxLength = 200;
    public const int NameMaxLength = 200;
    public const int TextMaxLength = 65_536;
    public const int MimeTypeMaxLength = 255;
    public const int FileNameMaxLength = 255;
    public const int MediaHandleMaxLength = 4_096;

    /// <summary>Identifiant du message chez le fournisseur : clé de déduplication (avec le tenant et la connexion).</summary>
    public required string ExternalMessageId { get; init; }

    /// <summary>
    /// Identité du contact chez le canal, sous forme canonique : pour WhatsApp, le numéro en chiffres uniquement
    /// (sans « + » ni suffixe de messagerie). C'est aussi l'adresse de réponse.
    /// </summary>
    public required string SenderId { get; init; }

    /// <summary>Nom d'affichage déclaré par le contact (non fiable, jamais utilisé comme identité).</summary>
    public string? SenderName { get; init; }

    public required InboundMessageType Type { get; init; }

    /// <summary>Corps du message (type <see cref="InboundMessageType.Text"/>) ou légende du média.</summary>
    public string? Text { get; init; }

    public InboundMedia? Media { get; init; }

    /// <summary>Horodatage d'envoi côté fournisseur, en UTC.</summary>
    public required DateTimeOffset SentAt { get; init; }

    /// <summary>Message auquel le client répond (citation), s'il y en a un.</summary>
    public string? ReplyToExternalMessageId { get; init; }

    /// <summary>Vérifie la cohérence du message. L'adaptateur renvoie « rien » plutôt qu'un message invalide.</summary>
    public Result Validate()
    {
        var problem = FindProblem();

        return problem is null
            ? Result.Success()
            : Result.Failure(Error.Validation("channels.invalid_inbound_message", problem));
    }

    private string? FindProblem()
    {
        if (!CanonicalValidation.IsIdentifier(ExternalMessageId, IdMaxLength))
        {
            return $"L'identifiant externe du message est requis ({IdMaxLength} caractères au plus).";
        }

        if (!CanonicalValidation.IsIdentifier(SenderId, IdMaxLength))
        {
            return $"L'identifiant de l'expéditeur est requis ({IdMaxLength} caractères au plus).";
        }

        if (SenderName is not null && SenderName.Length > NameMaxLength)
        {
            return $"Le nom de l'expéditeur ne peut pas dépasser {NameMaxLength} caractères.";
        }

        if (ReplyToExternalMessageId is not null
            && !CanonicalValidation.IsIdentifier(ReplyToExternalMessageId, IdMaxLength))
        {
            return "L'identifiant du message cité est invalide.";
        }

        if (!Enum.IsDefined(Type))
        {
            return $"Type de message inconnu : {Type}.";
        }

        if (!CanonicalValidation.IsUtcTimestamp(SentAt))
        {
            return "L'horodatage d'envoi doit être renseigné et en UTC.";
        }

        if (Text is not null && Text.Length > TextMaxLength)
        {
            return $"Le texte ne peut pas dépasser {TextMaxLength} caractères.";
        }

        switch (Type)
        {
            case InboundMessageType.Text:
                if (string.IsNullOrWhiteSpace(Text))
                {
                    return "Un message texte doit avoir un corps.";
                }

                return Media is null ? null : "Un message texte ne porte pas de média.";

            case InboundMessageType.Unsupported:
                return Media is null ? null : "Un contenu non géré ne porte pas de média.";

            default:
                return MediaProblem();
        }
    }

    private string? MediaProblem()
    {
        if (Media is null)
        {
            return $"Un message de type {Type} doit porter un média.";
        }

        if (!CanonicalValidation.IsMimeType(Media.MimeType, MimeTypeMaxLength))
        {
            return "Le type MIME du média est invalide.";
        }

        if (Media.FileName is not null && Media.FileName.Length > FileNameMaxLength)
        {
            return $"Le nom de fichier ne peut pas dépasser {FileNameMaxLength} caractères.";
        }

        if (Media.SizeBytes is <= 0)
        {
            return "La taille du média doit être positive.";
        }

        if (Media.DownloadUrl is not null && !CanonicalValidation.IsHttpUrl(Media.DownloadUrl, httpsOnly: false))
        {
            return "L'adresse de téléchargement du média doit être une URL http ou https absolue.";
        }

        if (Media.ProviderMediaHandle is not null && Media.ProviderMediaHandle.Length > MediaHandleMaxLength)
        {
            return $"La poignée du média ne peut pas dépasser {MediaHandleMaxLength} caractères.";
        }

        if (Media.DownloadUrl is null && string.IsNullOrWhiteSpace(Media.ProviderMediaHandle))
        {
            return "Le média doit avoir une adresse de téléchargement ou une poignée du fournisseur.";
        }

        return null;
    }
}
