using Agent24.Channels.Contracts.Messages;
using Agent24.Channels.Contracts.Providers;
using Agent24.Channels.Domain;

namespace Agent24.Channels.Application.Providers;

/// <summary>
/// Adaptateur d'un fournisseur de canal (Wuzapi, WhatsApp Cloud API…). Le reste du système ne parle qu'à cette
/// interface et aux messages canoniques (<see cref="InboundMessage"/>, <see cref="OutboundMessage"/>).
/// </summary>
/// <remarks>
/// <para>
/// <b>Cycle de vie</b> : sans état et sûr en concurrence (enregistré en singleton). Tout ce qui est propre à un
/// tenant vient de la <see cref="ChannelConnection"/> passée en paramètre, jamais d'un champ de l'adaptateur.
/// </para>
/// <para>
/// <b>Secrets</b> : l'adaptateur lit les siens avec <c>ChannelSecretsService</c> et ne les écrit jamais dans un log,
/// une exception ou un résultat.
/// </para>
/// <para>
/// <b>Erreurs</b> : un résultat prévisible du fournisseur (refus, hors fenêtre, session perdue, panne passagère)
/// est un <see cref="SendResult"/> en échec, pas une exception. Les méthodes sans valeur de retour
/// (<see cref="MarkAsReadAsync"/>, <see cref="SetPresenceAsync"/>) sont « au mieux » : un échec du fournisseur est journalisé
/// mais ne doit pas interrompre le traitement d'une conversation. L'annulation (<see cref="OperationCanceledException"/>) se propage.
/// </para>
/// </remarks>
public interface IChannelProvider
{
    /// <summary>Type de canal servi par cet adaptateur. Un seul adaptateur par type.</summary>
    ChannelType Type { get; }

    /// <summary>
    /// Vérifie l'authenticité d'un webhook : signature HMAC pour Meta, secret ou jeton pour Wuzapi, d'après le secret
    /// de webhook de la connexion. Comparaison en temps constant. À appeler avant tout enregistrement du contenu.
    /// </summary>
    /// <returns><c>true</c> seulement si la requête est authentique.</returns>
    bool VerifyWebhook(RawWebhook webhook, ChannelConnection connection);

    /// <summary>
    /// Traduit un webhook en message canonique.
    /// </summary>
    /// <returns>
    /// Le message, ou <c>null</c> pour tout événement à ignorer (accusé de livraison, présence, message envoyé par nous,
    /// conversation de groupe, charge utile non reconnue). Un message renvoyé a passé <see cref="InboundMessage.Validate"/>.
    /// </returns>
    Task<InboundMessage?> ParseWebhookAsync(RawWebhook webhook, ChannelConnection connection, CancellationToken ct);

    /// <summary>
    /// Envoie un message. L'appelant a déjà appliqué <see cref="ProviderCapabilities.CheckOutbound"/>.
    /// Aucun retry ici au-delà de la résilience HTTP de l'adaptateur : la stratégie de reprise appartient au consommateur
    /// d'envoi (M1.5.1), qui s'appuie sur <see cref="SendResult.IsRetryable"/>.
    /// </summary>
    Task<SendResult> SendAsync(OutboundMessage message, ChannelConnection connection, CancellationToken ct);

    /// <summary>
    /// Marque un message du client comme lu. Sans effet si <see cref="ProviderCapabilities.SupportsReadReceipts"/> est faux.
    /// </summary>
    /// <param name="contactId">Identité du contact (<see cref="InboundMessage.SenderId"/>) : Wuzapi exige la conversation.</param>
    /// <param name="externalMessageId">Identifiant du message chez le fournisseur (<see cref="InboundMessage.ExternalMessageId"/>).</param>
    Task MarkAsReadAsync(string contactId, string externalMessageId, ChannelConnection connection, CancellationToken ct);

    /// <summary>
    /// Affiche ou retire « en train d'écrire ». Sans effet si <see cref="ProviderCapabilities.SupportsTypingIndicator"/> est faux.
    /// </summary>
    Task SetPresenceAsync(PresenceState state, string recipientId, ChannelConnection connection, CancellationToken ct);

    /// <summary>Contraintes et possibilités du canal pour cette connexion (une valeur peut dépendre de la connexion).</summary>
    Task<ProviderCapabilities> GetCapabilitiesAsync(ChannelConnection connection, CancellationToken ct);
}
