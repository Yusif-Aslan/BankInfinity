// src/BankInfinity.Infrastructure/Scheduling/DailyInterestAccrualJob.cs
using BankInfinity.Application.Features.Interest.Commands.AccrueDailyInterest;
using MediatR;
using Microsoft.Extensions.Logging;
using Quartz;

namespace BankInfinity.Infrastructure.Scheduling;

/// <summary>Thin shell — cron '0 0 0 * * ?' (UTC midnight) — that sends AccrueDailyInterestCommand.</summary>
[DisallowConcurrentExecution]
public sealed class DailyInterestAccrualJob(ISender sender, ILogger<DailyInterestAccrualJob> logger) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        logger.LogInformation("Starting daily interest accrual job");

        var result = await sender.Send(new AccrueDailyInterestCommand(), context.CancellationToken).ConfigureAwait(false);

        if (result.IsFailure)
        {
            logger.LogError(
                "Daily interest accrual job failed: {ErrorCode} {ErrorMessage}",
                result.Error!.Code,
                result.Error.Message);
        }
    }
}
