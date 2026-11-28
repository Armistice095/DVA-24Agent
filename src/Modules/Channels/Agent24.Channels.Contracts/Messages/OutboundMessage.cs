using Agent24.SharedKernel;

namespace Agent24.Channels.Contracts.Messages;

/// <summary>
/// Nature du contenu d'un message sortant. Les valeurs numériques peuvent être stockées ou transmises :
/// ne jamais les renuméroter. Les <i>templates</i> WhatsApp Cloud (FR-206) s'ajouteront ici le moment venu.
/// </summary>
public enum OutboundMessageType
{
    Text = 1,

    Image = 2,

    Document = 3,
}

/// <summary>Média à envoyer. Le fournisseur le récupère à l'adresse indiquée, ou la lui transmet.</summary>
public sealed record OutboundMedia
{
    /// <summary>Adresse HTTPS à durée courte (URL signée du stockage d'objets). Ne jamais la journaliser.</summary>
    public required Uri Url { get; init; }

    public required string MimeType { get; init; }

    /// <summary>Taille réelle en octets, connue du stockage : elle sert à vérifier les limites du canal avant l'envoi.</summary>
    public required long SizeBytes { get; init; }

    /// <summary>Nom affiché au destinataire. Obligatoire pour un document.</summary>
    public string? FileName { get; init; }
}

/// <summary>
/// Message à envoyer à un client, indépendant du canal (voir <c>IChannelProvider.SendAsync</c>).
/// Enregistrement simple et sérialisable. Appeler <see cref="Validate"/>, puis
/// <c>ProviderCapabilities.CheckOutbound</c> pour les limites propres au canal.
/// </summary>
public sealed record OutboundMessage
{
    public const int IdMaxLength = 200;
    public const int MimeTypeMaxLength = 255;
    public const int FileNameMaxLength = 255;

    /// <summary>
    /// Identifiant du message côté 24Agent (clé d'idempotence de l'envoi : un retry ne doit pas produire
    /// un second message quand le fournisseur sait le dédupliquer).
    /// </summary>
    public required Guid ClientMessageId { get; init; }

    /// <summary>Adresse du destinataire sous forme canonique : <c>InboundMessage.SenderId</c> du contact.</summary>
    public required string RecipientId { get; init; }

    public required OutboundMessageType Type { get; init; }

    /// <summary>Corps du message (type <see cref="OutboundMessageType.Text"/>) ou légende du média.</summary>
    public string? Text { get; init; }

    public OutboundMedia? Media { get; init; }

    /// <summary>Message du client auquel on répond (citation), s'il y en a un.</summary>
    public string? ReplyToExternalMessageId { get; init; }

    public static OutboundMessage CreateText(
        Guid clientMessageId, string recipientId, string text, string? replyToExternalMessageId = null) =>
        new()
        {
            ClientMessageId = clientMessageId,
            RecipientId = recipientId,
            Type = OutboundMessageType.Text,
            Text = text,
            ReplyToExternalMessageId = replyToExternalMessageId,
        };

    public static OutboundMessage CreateImage(
        Guid clientMessageId, string recipientId, OutboundMedia media, string? caption = null) =>
        new()
        {
            ClientMessageId = clientMessageId,
            RecipientId = recipientId,
            Type = OutboundMessageType.Image,
            Media = media,
            Text = caption,
        };

    public static OutboundMessage CreateDocument(
        Guid clientMessageId, string recipientId, OutboundMedia media, string? caption = null) =>
        new()
        {
            ClientMessageId = clientMessageId,
            RecipientId = recipientId,
            Type = OutboundMessageType.Document,
            Media = media,
            Text = caption,
        };

    /// <summary>Vérifie la cohérence du message, sans tenir compte des limites d'un canal particulier.</summary>
    public Result Validate()
    {
        var problem = FindProblem();

        return problem is null
            ? Result.Success()
            : Result.Failure(Error.Validation("channels.invalid_outbound_message", problem));
    }

    private string? FindProblem()
    {
        if (ClientMessageId == Guid.Empty)
        {
            return "L'identifiant du message est requis.";
        }

        if (!CanonicalValidation.IsIdentifier(RecipientId, IdMaxLength))
        {
            return $"Le destinataire est requis ({IdMaxLength} caractères au plus).";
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

        if (Type == OutboundMessageType.Text)
        {
            if (string.IsNullOrWhiteSpace(Text))
            {
                return "Un message texte doit avoir un corps.";
            }

            return Media is null ? null : "Un message texte ne porte pas de média.";
        }

        return MediaProblem();
    }

    private string? MediaProblem()
    {
        if (Media is null)
        {
            return $"Un message de type {Type} doit porter un média.";
        }

        if (!CanonicalValidation.IsHttpUrl(Media.Url, httpsOnly: true))
        {
            return "L'adresse du média doit être une URL https absolue.";
        }

        if (!CanonicalValidation.IsMimeType(Media.MimeType, MimeTypeMaxLength))
        {
            return "Le type MIME du média est invalide.";
        }

        if (Media.SizeBytes <= 0)
        {
            return "La taille du média doit être positive.";
        }

        if (Media.FileName is not null && Media.FileName.Length > FileNameMaxLength)
        {
            return $"Le nom de fichier ne peut pas dépasser {FileNameMaxLength} caractères.";
        }

        if (Type == OutboundMessageType.Document && string.IsNullOrWhiteSpace(Media.FileName))
        {
            return "Un document doit avoir un nom de fichier.";
        }

        return null;
    }
}
