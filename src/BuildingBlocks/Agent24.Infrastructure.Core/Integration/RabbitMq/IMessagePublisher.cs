namespace Agent24.Infrastructure.Core.Integration.RabbitMq;

public interface IMessagePublisher
{
    /// <summary>Ne rend la main qu'une fois le message pris en charge par le broker ; lève une exception sinon.</summary>
    Task PublishAsync(MessageEnvelope envelope, CancellationToken cancellationToken);
}
