// src/BankInfinity.Infrastructure/Scheduling/OutboxCleanupJob.cs
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Quartz;

namespace BankInfinity.Infrastructure.Scheduling;

/// <summary>
/// Purges delivered outbox messages. Messages that exhausted their retries are never processed,
/// so they are kept for investigation.
/// </summary>
[DisallowConcurrentExecution]
public sealed class OutboxCleanupJob(
    BankInfinityDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ILogger<OutboxCleanupJob> logger)
    : IJob
{
    private static readonly TimeSpan ProcessedMessageRetention = TimeSpan.FromDays(7);

    public async Task Execute(IJobExecutionContext context)
    {
        var cutoffUtc = dateTimeProvider.UtcNow - ProcessedMessageRetention;

        var purgedMessages = await dbContext.OutboxMessages
            .Where(m => m.ProcessedAtUtc != null && m.ProcessedAtUtc < cutoffUtc)
            .ExecuteDeleteAsync(context.CancellationToken)
            .ConfigureAwait(false);

        logger.LogInformation("Outbox cleanup job purged {PurgedMessages} processed outbox messages", purgedMessages);
    }
}
