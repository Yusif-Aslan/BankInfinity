// src/BankInfinity.Infrastructure/Messaging/RabbitMq/RabbitMqConsumerBase.cs
using System.Text.Json;
using BankInfinity.Application.Common.Interfaces.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Retry;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace BankInfinity.Infrastructure.Messaging.RabbitMq;

/// <summary>
/// Two-layer retry: a handler failure is first retried in-process (fast, for short-lived
/// blips); if all in-process attempts fail, the message is republished to the next TTL-based
/// retry tier (slower, for more persistent issues); once every tier is exhausted it is nacked
/// without requeue, which routes it to the dead-letter queue. Never blocks the API thread —
/// this runs entirely inside a <see cref="BackgroundService"/>.
/// </summary>
public abstract class RabbitMqConsumerBase<TEvent>(
    RabbitMqConnectionProvider connectionProvider,
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger logger)
    : BackgroundService
    where TEvent : class
{
    private static readonly TimeSpan[] InProcessRetryDelays =
        [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(9)];

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    protected abstract string QueueName { get; }

    protected abstract string RoutingKey { get; }

    protected abstract string ConsumerName { get; }

    protected abstract Task HandleAsync(IServiceProvider services, TEvent integrationEvent, CancellationToken cancellationToken);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var connection = await connectionProvider.GetConnectionAsync(stoppingToken).ConfigureAwait(false);
        var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken).ConfigureAwait(false);

        await RabbitMqTopology
            .DeclareConsumerTopologyAsync(channel, options.Value.ExchangeName, QueueName, RoutingKey, stoppingToken)
            .ConfigureAwait(false);

        await channel.BasicQosAsync(0, prefetchCount: 10, global: false, stoppingToken).ConfigureAwait(false);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, delivery) => HandleDeliveryAsync(channel, delivery, stoppingToken);

        await channel.BasicConsumeAsync(QueueName, autoAck: false, consumer, stoppingToken).ConfigureAwait(false);

        // The consumer callback above drives all real work; this just keeps the
        // BackgroundService (and therefore the channel/consumer) alive.
        await Task.Delay(Timeout.Infinite, stoppingToken).ConfigureAwait(false);
    }

    private async Task HandleDeliveryAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken stoppingToken)
    {
        var pipeline = BuildInProcessRetryPipeline();

        try
        {
            await pipeline.ExecuteAsync(
                    async ct =>
                    {
                        using var scope = scopeFactory.CreateScope();

                        var integrationEvent = JsonSerializer.Deserialize<TEvent>(delivery.Body.Span, SerializerOptions)
                            ?? throw new InvalidOperationException("Failed to deserialize message body.");

                        await ProcessOnceAsync(scope.ServiceProvider, integrationEvent, delivery, ct).ConfigureAwait(false);
                    },
                    stoppingToken)
                .ConfigureAwait(false);

            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, stoppingToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Consumer {ConsumerName} failed after in-process retries for delivery tag {DeliveryTag}",
                ConsumerName,
                delivery.DeliveryTag);

            await HandleFailureAsync(channel, delivery, stoppingToken).ConfigureAwait(false);
        }
    }

    private async Task ProcessOnceAsync(
        IServiceProvider services,
        TEvent integrationEvent,
        BasicDeliverEventArgs delivery,
        CancellationToken cancellationToken)
    {
        var processedMessageStore = services.GetRequiredService<IProcessedMessageStore>();
        var messageId = ResolveMessageId(delivery);

        // Inbox pattern: dedupe BEFORE any side effect — RabbitMQ is at-least-once.
        var isNew = await processedMessageStore
            .TryMarkAsProcessedAsync(messageId, ConsumerName, cancellationToken)
            .ConfigureAwait(false);

        if (!isNew)
            return;

        await HandleAsync(services, integrationEvent, cancellationToken).ConfigureAwait(false);
    }

    private async Task HandleFailureAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken stoppingToken)
    {
        var nextTier = GetRetryTier(delivery);

        if (nextTier < RabbitMqTopology.RetryDelaysMs.Length)
        {
            await PublishToRetryTierAsync(channel, delivery, nextTier, stoppingToken).ConfigureAwait(false);
            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, stoppingToken).ConfigureAwait(false);
        }
        else
        {
            // Every retry tier is exhausted — nack without requeue routes to the DLX/DLQ.
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, stoppingToken).ConfigureAwait(false);
        }
    }

    private async Task PublishToRetryTierAsync(IChannel channel, BasicDeliverEventArgs delivery, int tier, CancellationToken cancellationToken)
    {
        var retryQueueName = RabbitMqTopology.GetRetryQueueName(QueueName, tier);

        var properties = new BasicProperties
        {
            Persistent = true,
            MessageId = delivery.BasicProperties.MessageId,
            ContentType = delivery.BasicProperties.ContentType,
            Headers = new Dictionary<string, object?> { ["x-retry-tier"] = tier }
        };

        await channel.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: retryQueueName,
                mandatory: false,
                basicProperties: properties,
                body: delivery.Body,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private static int GetRetryTier(BasicDeliverEventArgs delivery)
    {
        if (delivery.BasicProperties.Headers is { } headers &&
            headers.TryGetValue("x-retry-tier", out var value))
        {
            return value switch
            {
                int tier => tier + 1,
                long tier => (int)tier + 1,
                byte[] bytes when int.TryParse(System.Text.Encoding.UTF8.GetString(bytes), out var parsed) => parsed + 1,
                _ => 0
            };
        }

        return 0;
    }

    private static Guid ResolveMessageId(BasicDeliverEventArgs delivery) =>
        delivery.BasicProperties.MessageId is { Length: > 0 } id && Guid.TryParse(id, out var parsed)
            ? parsed
            : Guid.CreateVersion7();

    private static ResiliencePipeline BuildInProcessRetryPipeline() =>
        new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = InProcessRetryDelays.Length,
                DelayGenerator = args =>
                    new ValueTask<TimeSpan?>(InProcessRetryDelays[Math.Min(args.AttemptNumber, InProcessRetryDelays.Length - 1)]),
                ShouldHandle = new PredicateBuilder().Handle<Exception>()
            })
            .Build();
}
