// src/BankInfinity.Application/Common/Interfaces/Persistence/IAccountRepository.cs
using BankInfinity.Domain.Entities;

namespace BankInfinity.Application.Common.Interfaces.Persistence;

public interface IAccountRepository : IRepository<Account>
{
    /// <summary>
    /// Fetches accounts under a pessimistic row lock (<c>SELECT … FOR UPDATE</c>),
    /// ALWAYS ordered by ascending <c>Id</c> regardless of the order supplied.
    /// This ordering is the non-negotiable deadlock-avoidance guarantee for
    /// simultaneous opposing transfers (A→B racing B→A) — implementations must not
    /// relax it. Returns fewer entries than requested if some ids do not exist.
    /// </summary>
    Task<IReadOnlyList<Account>> GetForUpdateOrderedAsync(
        IReadOnlyCollection<Guid> accountIds,
        CancellationToken cancellationToken = default);

    Task<Account?> GetByAccountNumberAsync(string accountNumber, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Account>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<bool> IsOwnedByAsync(Guid accountId, Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Streamed so the nightly interest job never materialises the whole table.</summary>
    IAsyncEnumerable<Account> StreamActiveSavingsAccountsAsync(
        DateTime asOfUtc,
        int batchSize,
        CancellationToken cancellationToken = default);
}