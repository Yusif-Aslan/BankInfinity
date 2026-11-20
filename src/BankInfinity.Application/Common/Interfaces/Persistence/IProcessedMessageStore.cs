// src/BankInfinity.Application/Common/Interfaces/Persistence/IProcessedMessageStore.cs
namespace BankInfinity.Application.Common.Interfaces.Persistence;

/// <summary>
/// Inbox pattern (decision 1c-A). RabbitMQ guarantees at-least-once delivery, so every
/// consumer must dedupe on (MessageId, Consumer) before performing a side effect.
/// </summary>
public interface IProcessedMessageStore
{
    /// <summary>
    /// Atomically records the message as processed. Returns <c>false</c> if it was
    /// already recorded, in which case the consumer must ack and skip the side effect.
    /// Implement via <c>INSERT … ON CONFLICT DO NOTHING</c>.
    /// </summary>
    Task<bool> TryMarkAsProcessedAsync(
        Guid messageId,
        string consumerName,
        CancellationToken cancellationToken = default);

    Task<int> PurgeOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default);
}