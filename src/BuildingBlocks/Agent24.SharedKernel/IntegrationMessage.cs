namespace Agent24.SharedKernel;

/// <summary>
/// Message échangé via le broker (événement d'intégration ou commande asynchrone).
/// Il est écrit dans l'outbox avec les données métier, puis publié par le relais.
/// </summary>
public interface IIntegrationMessage
{
    /// <summary>Identifiant unique : clé d'idempotence côté consommateur.</summary>
    Guid MessageId { get; }

    DateTimeOffset OccurredOn { get; }
}

public abstract record IntegrationMessage : IIntegrationMessage
{
    public Guid MessageId { get; init; } = Guid.NewGuid();

    public DateTimeOffset OccurredOn { get; init; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Nom stable du message sur le broker (ex. « orders.order-confirmed.v1 »). Il est indépendant du nom
/// de la classe C#, qui peut donc être renommée. Un changement incompatible du contenu impose une nouvelle version.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class MessageNameAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}
