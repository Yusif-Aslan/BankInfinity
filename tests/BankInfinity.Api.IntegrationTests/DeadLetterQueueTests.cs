// tests/BankInfinity.Api.IntegrationTests/DeadLetterQueueTests.cs
using System.Text;
using RabbitMQ.Client;

namespace BankInfinity.Api.IntegrationTests;

[Collection(nameof(IntegrationTestCollection))]
public class DeadLetterQueueTests(IntegrationTestFixture fixture)
{
    private const string ExchangeName = "bankinfinity.events";
    private const string TransferCompletedQueueName = "bankinfinity.notifications.transfer-completed";

    [Fact]
    public async Task PoisonMessage_AfterEveryRetryTierIsExhausted_LandsInTheDeadLetterQueue()
    {
        // Simulates "every TTL-based retry tier has already been exhausted" by publishing with
        // the retry-tier header already at its last index. This verifies the terminal
        // DLQ-routing decision in seconds, rather than waiting through the real multi-minute
        // TTL cascade (5s/30s/2m tiers) that a fully organic poison message would take.
        const int lastRetryTierIndex = 2;

        using var connection = await fixture.CreateRabbitMqConnectionAsync(TestContext.Current.CancellationToken);
        using var channel = await connection.CreateChannelAsync(cancellationToken: TestContext.Current.CancellationToken);

        // Ensure the topology exists even if this test runs before any consumer has started.
        await BankInfinity.Infrastructure.Messaging.RabbitMq.RabbitMqTopology.DeclareConsumerTopologyAsync(
            channel, ExchangeName, TransferCompletedQueueName, "transfer.completed", TestContext.Current.CancellationToken);

        var body = Encoding.UTF8.GetBytes("{ not valid TransferCompletedEvent json");

        var properties = new BasicProperties
        {
            Persistent = true,
            MessageId = Guid.NewGuid().ToString(),
            ContentType = "application/json",
            Headers = new Dictionary<string, object?> { ["x-retry-tier"] = lastRetryTierIndex }
        };

        await channel.BasicPublishAsync(ExchangeName, "transfer.completed", mandatory: false, properties, body, TestContext.Current.CancellationToken);

        var dlqName = $"{TransferCompletedQueueName}.dlq";
        var messageCount = await PollForMessageCountAsync(channel, dlqName, minimumCount: 1, timeout: TimeSpan.FromSeconds(45), TestContext.Current.CancellationToken);

        messageCount.Should().BeGreaterThan(0, "a message that has exhausted every retry tier must end up in the dead-letter queue");
    }

    private static async Task<uint> PollForMessageCountAsync(IChannel channel, string queueName, uint minimumCount, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + timeout;
        uint lastCount = 0;

        while (DateTime.UtcNow < deadline)
        {
            var queueInfo = await channel.QueueDeclarePassiveAsync(queueName, cancellationToken);
            lastCount = queueInfo.MessageCount;

            if (lastCount >= minimumCount)
                return lastCount;

            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
        }

        return lastCount;
    }
}
