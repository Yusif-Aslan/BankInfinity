// src/BankInfinity.Infrastructure/Messaging/Outbox/OutboxRelayService.cs
using System.Text;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Infrastructure.Messaging.RabbitMq;
using BankInfinity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace BankInfinity.Infrastructure.Messaging.Outbox;

/// <summary>
/// Delivers committed <see cref="OutboxMessage"/> rows to RabbitMQ. Rows are claimed with
/// <c>FOR UPDATE SKIP LOCKED</c>, so several API replicas relay in parallel without publishing
/// the same row twice at the same time; a crash between publish and commit only causes a
/// redelivery with the same MessageId, which consumer inboxes discard.
/// </summary>
public sealed class OutboxRelayService(
    RabbitMqConnectionProvider connectionProvider,
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    IDateTimeProvider dateTimeProvider,
    ILogger<OutboxRelayService> logger)
    : BackgroundService
{
    private const int BatchSize = 50;

    private static readonly TimeSpan PollingInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ConfirmTimeout = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PollingInterval);

        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await RelayBatchAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Outbox relay iteration failed");
            }
        }
    }

    private async Task RelayBatchAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();

        if (!await HasDueMessagesAsync(dbContext, cancellationToken).ConfigureAwait(false))
            return;

        // The channel is opened before any row is claimed: during a broker outage no row locks
        // are held while the connection attempt waits, and no message spends a retry attempt on it.
        await using var channel = await TryOpenConfirmChannelAsync(cancellationToken).ConfigureAwait(false);

        if (channel is null)
            return;

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        var utcNow = dateTimeProvider.UtcNow;

        var batch = await dbContext.OutboxMessages
            .FromSql($"""
                SELECT * FROM "OutboxMessages"
                WHERE "ProcessedAtUtc" IS NULL
                  AND "Attempts" < {OutboxMessage.MaxAttempts}
                  AND "NextAttemptAtUtc" <= {utcNow}
                ORDER BY "Id"
                LIMIT {BatchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var message in batch)
            await RelayMessageAsync(channel, message, cancellationToken).ConfigureAwait(false);

        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    private Task<bool> HasDueMessagesAsync(BankInfinityDbContext dbContext, CancellationToken cancellationToken)
    {
        var utcNow = dateTimeProvider.UtcNow;

        return dbContext.OutboxMessages
            .AnyAsync(
                m => m.ProcessedAtUtc == null && m.Attempts < OutboxMessage.MaxAttempts && m.NextAttemptAtUtc <= utcNow,
                cancellationToken);
    }

    private async Task<IChannel?> TryOpenConfirmChannelAsync(CancellationToken cancellationToken)
    {
        try
        {
            var connection = await connectionProvider.GetConnectionAsync(cancellationToken).ConfigureAwait(false);

            // Publisher confirms: awaiting BasicPublishAsync on this channel does not return until
            // the broker has acknowledged the message, and throws if it was nacked.
            var channelOptions = new CreateChannelOptions(
                publisherConfirmationsEnabled: true,
                publisherConfirmationTrackingEnabled: true);

            return await connection.CreateChannelAsync(channelOptions, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is BrokerUnreachableException or AlreadyClosedException or OperationInterruptedException)
        {
            logger.LogWarning(ex, "RabbitMQ is unreachable; pending outbox messages stay queued until it is back");
            return null;
        }
    }

    private async Task RelayMessageAsync(IChannel channel, OutboxMessage message, CancellationToken cancellationToken)
    {
        try
        {
            using var confirmTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            confirmTimeout.CancelAfter(ConfirmTimeout);

            await PublishAsync(channel, message, confirmTimeout.Token).ConfigureAwait(false);

            message.MarkProcessed(dateTimeProvider.UtcNow);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            message.RecordFailure(ex.Message, dateTimeProvider.UtcNow);

            if (message.IsExhausted)
            {
                logger.LogError(
                    ex,
                    "Outbox message {MessageId} ({MessageType}) failed {Attempts} times and will not be retried",
                    message.Id,
                    message.Type,
                    message.Attempts);
            }
            else
            {
                logger.LogWarning(
                    ex,
                    "Outbox message {MessageId} ({MessageType}) failed attempt {Attempts}; next attempt at {NextAttemptAtUtc}",
                    message.Id,
                    message.Type,
                    message.Attempts,
                    message.NextAttemptAtUtc);
            }
        }
    }

    private async Task PublishAsync(IChannel channel, OutboxMessage message, CancellationToken cancellationToken)
    {
        var messageId = message.Id.ToString();

        var properties = new BasicProperties
        {
            Persistent = true,
            MessageId = messageId,
            ContentType = "application/json",
            Headers = new Dictionary<string, object?>
            {
                ["CorrelationId"] = Encoding.UTF8.GetBytes(message.CorrelationId),
                ["EventId"] = Encoding.UTF8.GetBytes(messageId)
            }
        };

        await channel.BasicPublishAsync(
                options.Value.ExchangeName,
                message.Type,
                mandatory: false,
                properties,
                Encoding.UTF8.GetBytes(message.Payload),
                cancellationToken)
            .ConfigureAwait(false);
    }
}
