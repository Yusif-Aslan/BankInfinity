// src/BankInfinity.Infrastructure/Persistence/UnitOfWork.cs
using System.Data;
using BankInfinity.Application.Common.Exceptions;
using BankInfinity.Application.Common.Interfaces.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace BankInfinity.Infrastructure.Persistence;

public sealed class UnitOfWork(BankInfinityDbContext dbContext) : IUnitOfWork
{
    private IDbContextTransaction? _currentTransaction;

    public bool HasActiveTransaction => _currentTransaction is not null;

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyConflictException("The record was modified by another operation.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "40001" or "40P01" })
        {
            throw new ConcurrencyConflictException("A serialization or deadlock failure occurred.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" } uniqueViolation)
        {
            throw new UniqueConstraintViolationException(uniqueViolation.ConstraintName ?? string.Empty, ex);
        }
    }

    public async Task<ITransactionScope> BeginTransactionAsync(
        IsolationLevel isolationLevel = IsolationLevel.ReadCommitted,
        CancellationToken cancellationToken = default)
    {
        var transaction = await dbContext.Database
            .BeginTransactionAsync(isolationLevel, cancellationToken)
            .ConfigureAwait(false);

        _currentTransaction = transaction;

        return new EfTransactionScope(transaction, () => _currentTransaction = null);
    }

    public void ClearTrackedChanges() => dbContext.ChangeTracker.Clear();

    private sealed class EfTransactionScope(IDbContextTransaction transaction, Action onDisposed) : ITransactionScope
    {
        public Task CommitAsync(CancellationToken cancellationToken = default) =>
            transaction.CommitAsync(cancellationToken);

        public Task RollbackAsync(CancellationToken cancellationToken = default) =>
            transaction.RollbackAsync(cancellationToken);

        public async ValueTask DisposeAsync()
        {
            onDisposed();
            await transaction.DisposeAsync().ConfigureAwait(false);
        }
    }
}
