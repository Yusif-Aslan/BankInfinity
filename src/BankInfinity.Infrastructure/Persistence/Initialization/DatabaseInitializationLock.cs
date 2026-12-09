// src/BankInfinity.Infrastructure/Persistence/Initialization/DatabaseInitializationLock.cs
using Microsoft.EntityFrameworkCore;

namespace BankInfinity.Infrastructure.Persistence.Initialization;

/// <summary>
/// Serializes startup writes across replicas that start together, so two of them cannot both see
/// a user missing and both create it. Released when the surrounding transaction ends.
/// </summary>
internal static class DatabaseInitializationLock
{
    private const long LockKey = 7_406_331_208_150_217_001;

    public static Task AcquireAsync(BankInfinityDbContext dbContext, CancellationToken cancellationToken) =>
        dbContext.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({LockKey})", cancellationToken);
}
