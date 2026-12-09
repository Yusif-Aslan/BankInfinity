// src/BankInfinity.Infrastructure/Persistence/Initialization/DatabaseInitializationService.cs
using System.Data.Common;
using BankInfinity.Application.Common.Interfaces.System;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Infrastructure.Persistence.Initialization;

/// <summary>
/// Writes the startup data once the schema is current. Migrations are applied by a separate job,
/// never here: this service only waits for them, in the background, so liveness is never held up
/// by a database that is still being migrated or is briefly unreachable.
/// </summary>
public sealed class DatabaseInitializationService(
    IServiceScopeFactory scopeFactory,
    DatabaseInitializationState state,
    DatabaseReadinessPolicy policy,
    IDateTimeProvider clock,
    ILogger<DatabaseInitializationService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var deadline = clock.UtcNow + policy.MaxWait;

        try
        {
            while (!await TryInitializeAsync(stoppingToken).ConfigureAwait(false))
            {
                if (clock.UtcNow >= deadline)
                {
                    logger.LogError(
                        "The database schema was not ready within {MaxWait}; startup data was not written and the scheduler stays stopped",
                        policy.MaxWait);

                    state.MarkFailed();
                    return;
                }

                await Task.Delay(policy.RetryInterval, stoppingToken).ConfigureAwait(false);
            }

            state.MarkCompleted();
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Host shutdown: everything waiting on the state is being stopped by the same token.
        }
        catch (Exception ex)
        {
            // Swallowed on purpose: an unhandled exception here would stop the whole host.
            logger.LogError(ex, "Database initialization failed");
            state.MarkFailed();
        }
    }

    /// <summary>False while the database is unreachable or migrations are pending; the caller retries.</summary>
    private async Task<bool> TryInitializeAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var services = scope.ServiceProvider;

        try
        {
            var dbContext = services.GetRequiredService<BankInfinityDbContext>();
            var pendingMigrations = (await dbContext.Database.GetPendingMigrationsAsync(cancellationToken).ConfigureAwait(false)).ToList();

            if (pendingMigrations.Count > 0)
            {
                logger.LogInformation(
                    "Waiting for {PendingMigrationCount} pending migrations, latest {LatestPendingMigration}",
                    pendingMigrations.Count,
                    pendingMigrations[^1]);

                return false;
            }

            await services.GetRequiredService<AdminBootstrapper>().RunAsync(cancellationToken).ConfigureAwait(false);

            if (services.GetService<DemoDataSeeder>() is { } demoDataSeeder)
                await demoDataSeeder.SeedAsync(cancellationToken).ConfigureAwait(false);

            return true;
        }
        catch (Exception ex) when (ex is DbException or DbUpdateException)
        {
            // Both steps are idempotent and commit atomically, so a retry after a dropped
            // connection starts from a consistent state.
            logger.LogWarning(ex, "The database is not reachable yet");
            return false;
        }
    }
}
