// src/BankInfinity.Application/Common/Messaging/IntegrationEvent.cs
namespace BankInfinity.Application.Common.Messaging;

/// <summary>
/// Base contract for everything crossing the RabbitMQ boundary. <see cref="EventId"/>
/// is the dedupe key consumers hand to <c>IProcessedMessageStore</c>.
/// </summary>
public abstract record IntegrationEvent
{
    public Guid EventId { get; init; } = Guid.CreateVersion7();
    public DateTime OccurredOnUtc { get; init; } = DateTime.UtcNow;
    public string CorrelationId { get; init; } = string.Empty;

    /// <summary>Routing key used by the publisher; overridden per event type.</summary>
    public abstract string EventType { get; }
}