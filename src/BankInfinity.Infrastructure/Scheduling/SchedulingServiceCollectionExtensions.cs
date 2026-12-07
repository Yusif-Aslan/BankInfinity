// src/BankInfinity.Infrastructure/Scheduling/SchedulingServiceCollectionExtensions.cs
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Quartz;

namespace BankInfinity.Infrastructure.Scheduling;

public static class SchedulingServiceCollectionExtensions
{
    public static IServiceCollection AddQuartzScheduling(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("Missing 'ConnectionStrings:Postgres' configuration.");

        services.AddQuartz(q =>
        {
            q.SchedulerId = "BankInfinity-Scheduler";

            // Persistent + clustered so API replicas can scale without double-firing jobs.
            q.UsePersistentStore(store =>
            {
                store.UseProperties = true;
                store.UsePostgres(connectionString);
                store.UseSystemTextJsonSerializer();
                store.UseClustering();
            });

            var dailyInterestJobKey = new JobKey(nameof(DailyInterestAccrualJob));

            q.AddJob<DailyInterestAccrualJob>(opts => opts.WithIdentity(dailyInterestJobKey));

            q.AddTrigger(opts => opts
                .ForJob(dailyInterestJobKey)
                .WithIdentity($"{nameof(DailyInterestAccrualJob)}-trigger")
                .WithCronSchedule("0 0 0 * * ?", cron => cron.InTimeZone(TimeZoneInfo.Utc)));

            var cleanupJobKey = new JobKey(nameof(IdempotencyKeyCleanupJob));

            q.AddJob<IdempotencyKeyCleanupJob>(opts => opts.WithIdentity(cleanupJobKey));

            q.AddTrigger(opts => opts
                .ForJob(cleanupJobKey)
                .WithIdentity($"{nameof(IdempotencyKeyCleanupJob)}-trigger")
                .WithCronSchedule("0 0 3 * * ?", cron => cron.InTimeZone(TimeZoneInfo.Utc)));

            var outboxCleanupJobKey = new JobKey(nameof(OutboxCleanupJob));

            q.AddJob<OutboxCleanupJob>(opts => opts.WithIdentity(outboxCleanupJobKey));

            q.AddTrigger(opts => opts
                .ForJob(outboxCleanupJobKey)
                .WithIdentity($"{nameof(OutboxCleanupJob)}-trigger")
                .WithCronSchedule("0 30 3 * * ?", cron => cron.InTimeZone(TimeZoneInfo.Utc)));
        });

        services.AddQuartzHostedService(opts => opts.WaitForJobsToComplete = true);

        return services;
    }
}
