using Agent24.SharedKernel;

namespace Agent24.Channels.Contracts.Messages;

/// <summary>Cause d'un échec d'envoi : elle décide de la suite (réessayer, abandonner, reconnecter).</summary>
public enum SendFailureKind
{
    /// <summary>Échec passager (réseau, délai dépassé, 5xx, limite de débit) : l'envoi peut être retenté tel quel.</summary>
    Transient = 1,

    /// <summary>Refus définitif du fournisseur (destinataire invalide, média refusé…) : inutile de réessayer.</summary>
    Rejected = 2,

    /// <summary>Hors fenêtre de réponse : seul un template approuvé peut partir (WhatsApp Cloud). Erreur métier que l'agent sait gérer.</summary>
    ReplyWindowClosed = 3,

    /// <summary>Session du canal perdue (déconnexion, jeton révoqué) : un nouveau couplage est nécessaire avant tout envoi.</summary>
    SessionDisconnected = 4,
}

/// <summary>
/// Issue d'un envoi. Un adaptateur de canal <b>ne lève pas d'exception</b> pour un résultat prévisible du fournisseur :
/// il renvoie un échec typé. Les exceptions restent réservées à l'anormal (annulation, défaut de programmation).
/// </summary>
public sealed class SendResult
{
    private SendResult(string? externalMessageId, SendFailureKind? failureKind, Error? reason)
    {
        ExternalMessageId = externalMessageId;
        FailureKind = failureKind;
        Reason = reason;
    }

    public bool IsSuccess => FailureKind is null;

    /// <summary>Identifiant du message chez le fournisseur (lie les accusés de livraison). Renseigné si l'envoi a réussi.</summary>
    public string? ExternalMessageId { get; }

    public SendFailureKind? FailureKind { get; }

    /// <summary>Code et message de l'échec. Le message est journalisé : il ne doit contenir ni secret ni donnée du client.</summary>
    public Error? Reason { get; }

    /// <summary>Vrai seulement pour un échec passager.</summary>
    public bool IsRetryable => FailureKind == SendFailureKind.Transient;

    public static SendResult Success(string externalMessageId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(externalMessageId);

        return new SendResult(externalMessageId, null, null);
    }

    public static SendResult Failure(SendFailureKind kind, string code, string message)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Cause d'échec inconnue.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        return new SendResult(null, kind, Error.Failure(code, message));
    }
}
