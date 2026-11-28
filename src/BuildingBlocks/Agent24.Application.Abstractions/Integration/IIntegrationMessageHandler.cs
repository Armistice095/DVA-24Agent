using Agent24.SharedKernel;

namespace Agent24.Application.Abstractions.Integration;

/// <summary>
/// Traite un message reçu du broker. Le tenant est déjà résolu et une transaction est ouverte :
/// les écritures faites via le DbContext du module sont validées une seule fois par message (inbox).
/// Toute exception annule la transaction et provoque une nouvelle tentative.
/// </summary>
/// <remarks>
/// Les effets hors base (appel HTTP, envoi d'un message au client) ne sont PAS couverts par la transaction :
/// ils doivent être idempotents par eux-mêmes.
/// </remarks>
public interface IIntegrationMessageHandler<in TMessage>
    where TMessage : IIntegrationMessage
{
    Task Handle(TMessage message, CancellationToken cancellationToken);
}
