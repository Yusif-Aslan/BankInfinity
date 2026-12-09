// src/BankInfinity.Infrastructure/Scheduling/SchedulerStartupService.cs
using BankInfinity.Infrastructure.Persistence.Initialization;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Quartz;

namespace BankInfinity.Infrastructure.Scheduling;

/// <summary>
/// Starts the Quartz scheduler only once database initialization has completed. Creating the
/// scheduler validates its tables and registers the jobs, so on a database whose migrations are
/// still running it would fail, and with it the whole host.
/// </summary>
public sealed class SchedulerStartupService(
    ISchedulerFactory schedulerFactory,
    DatabaseInitializationState initializationState,
    ILogger<SchedulerStartupService> logger)
    : BackgroundService
{
    private IScheduler? _scheduler;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            var status = await initializationState.WhenFinished.WaitAsync(stoppingToken).ConfigureAwait(false);

            if (status != DatabaseInitializationStatus.Completed)
            {
                logger.LogError("The scheduler was not started because database initialization did not complete");
                return;
            }

            var scheduler = await schedulerFactory.GetScheduler(stoppingToken).ConfigureAwait(false);
            await scheduler.Start(stoppingToken).ConfigureAwait(false);
            _scheduler = scheduler;

            logger.LogInformation("Scheduler {SchedulerName} started", scheduler.SchedulerName);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Host shutdown before the database was ready: there is nothing to stop.
        }
        catch (Exception ex)
        {
            // Swallowed on purpose: an unhandled exception here would stop the whole host.
            logger.LogError(ex, "The scheduler could not be started");
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken).ConfigureAwait(false);

        if (_scheduler is not null)
            await _scheduler.Shutdown(waitForJobsToComplete: true, cancellationToken).ConfigureAwait(false);
    }
}
