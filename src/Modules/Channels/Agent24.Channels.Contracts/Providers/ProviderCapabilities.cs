using Agent24.Channels.Contracts.Messages;
using Agent24.SharedKernel;

namespace Agent24.Channels.Contracts.Providers;

/// <summary>Limites d'un type de média sortant sur un canal.</summary>
public sealed record MediaLimits
{
    /// <summary>Taille maximale en octets.</summary>
    public required long MaxBytes { get; init; }

    /// <summary>Types MIME acceptés (paramètres ignorés, casse ignorée). <c>null</c> : tous.</summary>
    public IReadOnlyCollection<string>? AllowedMimeTypes { get; init; }

    public bool AllowsMimeType(string mimeType)
    {
        if (AllowedMimeTypes is null)
        {
            return true;
        }

        var normalized = CanonicalValidation.NormalizeMimeType(mimeType);

        return AllowedMimeTypes.Any(allowed =>
            string.Equals(CanonicalValidation.NormalizeMimeType(allowed), normalized, StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>
/// Contraintes et possibilités d'un canal (voir <c>01-architecture.md</c> §9.1). Elles évitent les
/// <c>if (whatsapp)</c> éparpillés : le reste du code interroge ces valeurs au lieu de connaître le fournisseur.
/// </summary>
/// <remarks>
/// Les valeurs par défaut sont celles d'un canal texte sans média, sans présence et sans fenêtre de réponse.
/// Chaque adaptateur renseigne ce qu'il supporte réellement.
/// </remarks>
public sealed record ProviderCapabilities
{
    /// <summary>Le canal sait marquer un message comme lu. Sinon, <c>MarkAsReadAsync</c> est sans effet.</summary>
    public bool SupportsReadReceipts { get; init; }

    /// <summary>Le canal sait afficher « en train d'écrire ». Sinon, <c>SetPresenceAsync</c> est sans effet.</summary>
    public bool SupportsTypingIndicator { get; init; }

    /// <summary>Intervalle de renouvellement de la présence <c>Composing</c> (<c>TypingKeepAlive</c>). <c>null</c> sans présence.</summary>
    public TimeSpan? TypingRefreshInterval { get; init; }

    /// <summary>
    /// Fenêtre pendant laquelle une réponse libre est permise après le dernier message du client (24 h sur WhatsApp Cloud).
    /// Hors fenêtre, seul un template approuvé peut partir. <c>null</c> : pas de fenêtre imposée.
    /// </summary>
    public TimeSpan? ReplyWindow { get; init; }

    public int MaxTextLength { get; init; } = 4_096;

    /// <summary>Longueur maximale de la légende d'un média.</summary>
    public int MaxCaptionLength { get; init; } = 1_024;

    /// <summary>Limites des images sortantes. <c>null</c> : le canal n'envoie pas d'images.</summary>
    public MediaLimits? Image { get; init; }

    /// <summary>Limites des documents sortants. <c>null</c> : le canal n'envoie pas de documents.</summary>
    public MediaLimits? Document { get; init; }

    public bool SupportsOutbound(OutboundMessageType type) => type switch
    {
        OutboundMessageType.Text => true,
        OutboundMessageType.Image => Image is not null,
        OutboundMessageType.Document => Document is not null,
        _ => false,
    };

    /// <summary>
    /// Vrai si une réponse libre est permise. <paramref name="lastInboundAt"/> est la date du dernier message du client ;
    /// sans message du client, une fenêtre imposée est considérée comme fermée.
    /// </summary>
    public bool IsWithinReplyWindow(DateTimeOffset? lastInboundAt, DateTimeOffset now)
    {
        if (ReplyWindow is null)
        {
            return true;
        }

        return lastInboundAt is not null && now - lastInboundAt.Value <= ReplyWindow.Value;
    }

    /// <summary>
    /// Vérifie qu'un message respecte les limites de ce canal (type, longueur, type MIME, taille).
    /// À appeler avant l'envoi : l'échec est une erreur métier, pas un appel réseau perdu.
    /// </summary>
    public Result CheckOutbound(OutboundMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var structure = message.Validate();
        if (structure.IsFailure)
        {
            return structure;
        }

        if (!SupportsOutbound(message.Type))
        {
            return Result.Failure(Error.Validation(
                "channels.unsupported_outbound_type",
                $"Ce canal ne permet pas d'envoyer ce type de message ({message.Type})."));
        }

        if (message.Type == OutboundMessageType.Text)
        {
            return message.Text!.Length > MaxTextLength
                ? Result.Failure(Error.Validation(
                    "channels.outbound_text_too_long",
                    $"Le texte dépasse la limite du canal ({MaxTextLength} caractères)."))
                : Result.Success();
        }

        if (message.Text is not null && message.Text.Length > MaxCaptionLength)
        {
            return Result.Failure(Error.Validation(
                "channels.outbound_caption_too_long",
                $"La légende dépasse la limite du canal ({MaxCaptionLength} caractères)."));
        }

        var limits = message.Type == OutboundMessageType.Image ? Image! : Document!;
        var media = message.Media!;

        if (media.SizeBytes > limits.MaxBytes)
        {
            return Result.Failure(Error.Validation(
                "channels.outbound_media_too_large",
                $"Le média dépasse la taille maximale du canal ({limits.MaxBytes} octets)."));
        }

        if (!limits.AllowsMimeType(media.MimeType))
        {
            return Result.Failure(Error.Validation(
                "channels.outbound_media_type_not_allowed",
                "Ce type de média n'est pas accepté par le canal."));
        }

        return Result.Success();
    }
}
