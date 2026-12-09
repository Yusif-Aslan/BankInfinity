// src/BankInfinity.Infrastructure/Persistence/Initialization/DatabaseInitializationState.cs
namespace BankInfinity.Infrastructure.Persistence.Initialization;

/// <summary>
/// Whether the schema is in place and the startup data has been written. Readiness and every
/// component that must not touch the database earlier (the scheduler) wait on it.
/// </summary>
public sealed class DatabaseInitializationState
{
    private readonly TaskCompletionSource<DatabaseInitializationStatus> _finished =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public DatabaseInitializationStatus Status =>
        _finished.Task.IsCompletedSuccessfully ? _finished.Task.Result : DatabaseInitializationStatus.Pending;

    /// <summary>Completes once with <see cref="DatabaseInitializationStatus.Completed"/> or <see cref="DatabaseInitializationStatus.Failed"/>; never faults.</summary>
    public Task<DatabaseInitializationStatus> WhenFinished => _finished.Task;

    internal void MarkCompleted() => _finished.TrySetResult(DatabaseInitializationStatus.Completed);

    internal void MarkFailed() => _finished.TrySetResult(DatabaseInitializationStatus.Failed);
}
