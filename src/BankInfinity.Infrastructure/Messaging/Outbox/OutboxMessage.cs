// src/BankInfinity.Infrastructure/Messaging/Outbox/OutboxMessage.cs
namespace BankInfinity.Infrastructure.Messaging.Outbox;

/// <summary>
/// An integration event stored in the same database transaction as the business change that
/// raised it. <see cref="OutboxRelayService"/> delivers it to RabbitMQ after commit, always with
/// <see cref="Id"/> as the AMQP MessageId, so consumer inboxes deduplicate redeliveries.
/// </summary>
public sealed class OutboxMessage
{
    public const int MaxAttempts = 10;

    private const int LastErrorMaxLength = 2000;

    private static readonly TimeSpan BaseRetryDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromMinutes(30);

    public OutboxMessage(Guid id, string type, string payload, string correlationId, DateTime occurredAtUtc)
    {
        Id = id;
        Type = type;
        Payload = payload;
        CorrelationId = correlationId;
        OccurredAtUtc = occurredAtUtc;
        NextAttemptAtUtc = occurredAtUtc;
    }

    public Guid Id { get; private set; }

    /// <summary>The RabbitMQ routing key of the event.</summary>
    public string Type { get; private set; }

    /// <summary>The event serialized exactly as consumers deserialize it.</summary>
    public string Payload { get; private set; }

    public string CorrelationId { get; private set; }

    public DateTime OccurredAtUtc { get; private set; }

    public DateTime? ProcessedAtUtc { get; private set; }

    public int Attempts { get; private set; }

    public DateTime NextAttemptAtUtc { get; private set; }

    public string? LastError { get; private set; }

    public bool IsExhausted => Attempts >= MaxAttempts;

    public void MarkProcessed(DateTime utcNow) => ProcessedAtUtc = utcNow;

    public void RecordFailure(string error, DateTime utcNow)
    {
        Attempts++;
        LastError = error.Length <= LastErrorMaxLength ? error : error[..LastErrorMaxLength];
        NextAttemptAtUtc = utcNow + GetRetryDelay(Attempts);
    }

    /// <summary>Exponential backoff after the given number of failed attempts: 5 s, 10 s, 20 s … capped at 30 min.</summary>
    public static TimeSpan GetRetryDelay(int failedAttempts)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(failedAttempts, 1);

        // Past 2^9 the cap is already reached; bounding the exponent keeps the multiplication finite.
        var exponent = Math.Min(failedAttempts - 1, 9);
        var delay = BaseRetryDelay * Math.Pow(2, exponent);

        return delay < MaxRetryDelay ? delay : MaxRetryDelay;
    }
}
