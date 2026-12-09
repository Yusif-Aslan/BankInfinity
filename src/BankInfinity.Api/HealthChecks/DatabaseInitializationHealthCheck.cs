// src/BankInfinity.Api/HealthChecks/DatabaseInitializationHealthCheck.cs
using BankInfinity.Infrastructure.Persistence.Initialization;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace BankInfinity.Api.HealthChecks;

/// <summary>Keeps the replica out of rotation until the schema is current and the startup data is written.</summary>
public sealed class DatabaseInitializationHealthCheck(DatabaseInitializationState state) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(state.Status switch
        {
            DatabaseInitializationStatus.Completed => HealthCheckResult.Healthy(),
            DatabaseInitializationStatus.Failed => HealthCheckResult.Unhealthy("Database initialization gave up."),
            _ => HealthCheckResult.Unhealthy("Waiting for the database schema.")
        });
}
