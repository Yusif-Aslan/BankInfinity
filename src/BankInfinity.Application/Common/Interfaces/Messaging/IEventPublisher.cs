// src/BankInfinity.Application/Common/Interfaces/Messaging/IEventPublisher.cs
using BankInfinity.Application.Common.Messaging;

namespace BankInfinity.Application.Common.Interfaces.Messaging;

public interface IEventPublisher
{
    /// <summary>
    /// Publishes a persistent message with publisher confirms. Implementations must
    /// propagate <c>CorrelationId</c> and <c>EventId</c> as AMQP headers.
    /// </summary>
    Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken = default)
        where TEvent : IntegrationEvent;
}