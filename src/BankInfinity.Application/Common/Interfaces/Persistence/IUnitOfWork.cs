// src/BankInfinity.Application/Common/Interfaces/Persistence/IUnitOfWork.cs
using System.Data;

namespace BankInfinity.Application.Common.Interfaces.Persistence;

/// <summary>
/// Abstraction over the EF Core transaction so the Application layer never sees
/// <c>IDbContextTransaction</c>.
/// </summary>
public interface ITransactionScope : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken = default);
    Task RollbackAsync(CancellationToken cancellationToken = default);
}

public interface IUnitOfWork
{
    /// <summary>
    /// Persists tracked changes. Implementations MUST translate ORM concurrency failures
    /// into <see cref="Exceptions.ConcurrencyConflictException"/> and unique violations into
    /// <see cref="Exceptions.UniqueConstraintViolationException"/>.
    /// </summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    Task<ITransactionScope> BeginTransactionAsync(
        IsolationLevel isolationLevel = IsolationLevel.ReadCommitted,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Forgets every tracked entity and pending change. Needed by handlers that run several
    /// transactions in one scope: after a rollback the in-memory changes would otherwise be
    /// saved again by the next transaction, outside its locks.
    /// </summary>
    void ClearTrackedChanges();

    bool HasActiveTransaction { get; }
}