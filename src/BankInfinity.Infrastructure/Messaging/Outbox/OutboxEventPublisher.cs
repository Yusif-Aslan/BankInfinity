// src/BankInfinity.Infrastructure/Messaging/Outbox/OutboxEventPublisher.cs
using System.Text.Json;
using BankInfinity.Application.Common.Interfaces.Messaging;
using BankInfinity.Application.Common.Messaging;
using BankInfinity.Infrastructure.Persistence;

namespace BankInfinity.Infrastructure.Messaging.Outbox;

/// <summary>
/// Adds the event to the request's <see cref="BankInfinityDbContext"/> instead of talking to the
/// broker, so it is committed or rolled back together with the business change.
/// </summary>
public sealed class OutboxEventPublisher(BankInfinityDbContext dbContext) : IEventPublisher
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken = default)
        where TEvent : IntegrationEvent
    {
        var payload = JsonSerializer.Serialize(integrationEvent, SerializerOptions);

        dbContext.OutboxMessages.Add(new OutboxMessage(
            integrationEvent.EventId,
            integrationEvent.EventType,
            payload,
            integrationEvent.CorrelationId,
            integrationEvent.OccurredOnUtc));

        return Task.CompletedTask;
    }
}
