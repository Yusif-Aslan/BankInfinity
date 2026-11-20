// tests/BankInfinity.Application.UnitTests/TestSupport/FakeTransactionScope.cs
using BankInfinity.Application.Common.Interfaces.Persistence;

namespace BankInfinity.Application.UnitTests.TestSupport;

/// <summary>Shared fake for handlers that manage their own transaction (TransferFunds, RegisterUser).</summary>
public sealed class FakeTransactionScope : ITransactionScope
{
    public bool Committed { get; private set; }

    public bool RolledBack { get; private set; }

    public Task CommitAsync(CancellationToken cancellationToken = default)
    {
        Committed = true;
        return Task.CompletedTask;
    }

    public Task RollbackAsync(CancellationToken cancellationToken = default)
    {
        RolledBack = true;
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
