using Agent24.SharedKernel;

namespace Agent24.Application.Abstractions.Integration;

/// <summary>
/// Boîte d'envoi transactionnelle. Publier n'envoie rien immédiatement : le message est enregistré
/// avec les données métier au prochain SaveChanges, puis transmis au broker par le relais.
/// </summary>
public interface IOutbox
{
    void Publish(IIntegrationMessage message);
}
