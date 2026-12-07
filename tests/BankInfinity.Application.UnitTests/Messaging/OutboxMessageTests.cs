// tests/BankInfinity.Application.UnitTests/Messaging/OutboxMessageTests.cs
using BankInfinity.Infrastructure.Messaging.Outbox;

namespace BankInfinity.Application.UnitTests.Messaging;

public class OutboxMessageTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);

    private static OutboxMessage CreateMessage() =>
        new(Guid.CreateVersion7(), "user.registered", "{}", "correlation-id", Now);

    [Theory]
    [InlineData(1, 5)]
    [InlineData(2, 10)]
    [InlineData(3, 20)]
    [InlineData(8, 640)]
    [InlineData(9, 1280)]
    [InlineData(10, 1800)]
    [InlineData(50, 1800)]
    public void GetRetryDelay_DoublesFromFiveSecondsAndCapsAtThirtyMinutes(int failedAttempts, int expectedSeconds)
    {
        OutboxMessage.GetRetryDelay(failedAttempts).Should().Be(TimeSpan.FromSeconds(expectedSeconds));
    }

    [Fact]
    public void NewMessage_IsDueImmediatelyAndUnprocessed()
    {
        var message = CreateMessage();

        message.NextAttemptAtUtc.Should().Be(Now);
        message.ProcessedAtUtc.Should().BeNull();
        message.Attempts.Should().Be(0);
    }

    [Fact]
    public void RecordFailure_IncrementsAttemptsAndSchedulesNextAttemptWithBackoff()
    {
        var message = CreateMessage();

        message.RecordFailure("broker nacked", Now);
        message.RecordFailure("broker nacked", Now);

        message.Attempts.Should().Be(2);
        message.NextAttemptAtUtc.Should().Be(Now.AddSeconds(10));
        message.LastError.Should().Be("broker nacked");
        message.IsExhausted.Should().BeFalse();
    }

    [Fact]
    public void RecordFailure_TenthFailure_ExhaustsTheMessage()
    {
        var message = CreateMessage();

        for (var attempt = 0; attempt < OutboxMessage.MaxAttempts; attempt++)
            message.RecordFailure("broker unreachable", Now);

        message.Attempts.Should().Be(10);
        message.IsExhausted.Should().BeTrue();
    }

    [Fact]
    public void RecordFailure_LongError_IsTruncated()
    {
        var message = CreateMessage();

        message.RecordFailure(new string('x', 5000), Now);

        message.LastError.Should().HaveLength(2000);
    }

    [Fact]
    public void MarkProcessed_SetsProcessedTime()
    {
        var message = CreateMessage();

        message.MarkProcessed(Now);

        message.ProcessedAtUtc.Should().Be(Now);
    }
}
