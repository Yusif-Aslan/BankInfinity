// src/BankInfinity.Infrastructure/Persistence/Initialization/DatabaseReadinessPolicy.cs
namespace BankInfinity.Infrastructure.Persistence.Initialization;

/// <summary>
/// How long startup waits for the database and its migrations. Migrations are applied by a
/// separate job that may still be running when a replica starts.
/// </summary>
public sealed record DatabaseReadinessPolicy(TimeSpan RetryInterval, TimeSpan MaxWait)
{
    public static DatabaseReadinessPolicy Default { get; } = new(TimeSpan.FromSeconds(10), TimeSpan.FromMinutes(10));
}
