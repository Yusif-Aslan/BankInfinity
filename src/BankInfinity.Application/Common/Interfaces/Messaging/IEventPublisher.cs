// src/BankInfinity.Application/Common/Interfaces/Messaging/IEventPublisher.cs
using BankInfinity.Application.Common.Messaging;

namespace BankInfinity.Application.Common.Interfaces.Messaging;

public interface IEventPublisher
{
    /// <summary>
    /// Records the event in the transactional outbox of the current unit of work. It is stored
    /// by the next <c>SaveChanges</c>, in the same transaction as the business change, and
    /// delivered to RabbitMQ only after commit — so call it before <c>SaveChanges</c>/commit.
    /// </summary>
    Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken = default)
        where TEvent : IntegrationEvent;
}
