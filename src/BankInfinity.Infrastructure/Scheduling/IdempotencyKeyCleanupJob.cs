// src/BankInfinity.Infrastructure/Scheduling/IdempotencyKeyCleanupJob.cs
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using Microsoft.Extensions.Logging;
using Quartz;

namespace BankInfinity.Infrastructure.Scheduling;

/// <summary>Purges expired idempotency keys and stale processed-message (inbox) records.</summary>
[DisallowConcurrentExecution]
public sealed class IdempotencyKeyCleanupJob(
    IIdempotencyKeyStore idempotencyKeyStore,
    IProcessedMessageStore processedMessageStore,
    IDateTimeProvider dateTimeProvider,
    ILogger<IdempotencyKeyCleanupJob> logger)
    : IJob
{
    private static readonly TimeSpan ProcessedMessageRetention = TimeSpan.FromDays(7);

    public async Task Execute(IJobExecutionContext context)
    {
        var utcNow = dateTimeProvider.UtcNow;

        var purgedKeys = await idempotencyKeyStore
            .PurgeExpiredAsync(utcNow, context.CancellationToken)
            .ConfigureAwait(false);

        var purgedMessages = await processedMessageStore
            .PurgeOlderThanAsync(utcNow - ProcessedMessageRetention, context.CancellationToken)
            .ConfigureAwait(false);

        logger.LogInformation(
            "Cleanup job purged {PurgedKeys} idempotency keys and {PurgedMessages} processed-message records",
            purgedKeys,
            purgedMessages);
    }
}
