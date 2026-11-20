// src/BankInfinity.Infrastructure/Messaging/RabbitMq/RabbitMqTopology.cs
using RabbitMQ.Client;

namespace BankInfinity.Infrastructure.Messaging.RabbitMq;

/// <summary>
/// Topic exchange + one durable queue per consumer, each with its own dead-letter exchange.
/// Retry is TTL-based: increasing-delay tiers dead-letter back to the main exchange/routing
/// key once their TTL expires, so a redelivered message re-enters the main queue.
/// </summary>
public static class RabbitMqTopology
{
    public static readonly int[] RetryDelaysMs = [5_000, 30_000, 120_000]; // 5s, 30s, 2m

    public static async Task DeclareConsumerTopologyAsync(
        IChannel channel,
        string exchangeName,
        string queueName,
        string routingKey,
        CancellationToken cancellationToken = default)
    {
        await channel.ExchangeDeclareAsync(exchangeName, ExchangeType.Topic, durable: true, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var dlxName = $"{queueName}.dlx";
        var dlqName = $"{queueName}.dlq";

        await channel.ExchangeDeclareAsync(dlxName, ExchangeType.Fanout, durable: true, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        await channel.QueueDeclareAsync(dlqName, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        await channel.QueueBindAsync(dlqName, dlxName, routingKey: string.Empty, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var mainQueueArgs = new Dictionary<string, object?> { ["x-dead-letter-exchange"] = dlxName };

        await channel.QueueDeclareAsync(
                queueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: mainQueueArgs,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        await channel.QueueBindAsync(queueName, exchangeName, routingKey, cancellationToken: cancellationToken).ConfigureAwait(false);

        for (var tier = 0; tier < RetryDelaysMs.Length; tier++)
        {
            var retryQueueName = GetRetryQueueName(queueName, tier);

            var retryArgs = new Dictionary<string, object?>
            {
                ["x-message-ttl"] = RetryDelaysMs[tier],
                ["x-dead-letter-exchange"] = exchangeName,
                ["x-dead-letter-routing-key"] = routingKey
            };

            await channel.QueueDeclareAsync(
                    retryQueueName,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    arguments: retryArgs,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }
    }

    public static string GetRetryQueueName(string queueName, int tier) => $"{queueName}.retry-{tier}";
}
