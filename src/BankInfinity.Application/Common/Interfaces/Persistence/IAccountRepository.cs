// src/BankInfinity.Application/Common/Interfaces/Persistence/IAccountRepository.cs
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.Common.Interfaces.Persistence;

public interface IAccountRepository : IRepository<Account>
{
    /// <summary>
    /// Fetches accounts under a pessimistic row lock (<c>SELECT … FOR UPDATE</c>),
    /// ALWAYS ordered by ascending <c>Id</c> regardless of the order supplied.
    /// This ordering is the non-negotiable deadlock-avoidance guarantee for
    /// simultaneous opposing transfers (A→B racing B→A) — implementations must not
    /// relax it. Returns fewer entries than requested if some ids do not exist.
    /// <para>
    /// Across aggregates the order is accounts first, then their cards
    /// (<see cref="ICardRepository.GetForUpdateAsync"/>,
    /// <see cref="ICardRepository.GetNonTerminatedByAccountIdForUpdateAsync"/>): a card payment and
    /// account closing both follow it, and commands that lock only a card (freeze, unfreeze,
    /// terminate) never take an account lock afterwards, so none of them can deadlock another.
    /// </para>
    /// </summary>
    Task<IReadOnlyList<Account>> GetForUpdateOrderedAsync(
        IReadOnlyCollection<Guid> accountIds,
        CancellationToken cancellationToken = default);

    Task<Account?> GetByIbanAsync(string iban, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Account>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<bool> IsOwnedByAsync(Guid accountId, Guid userId, CancellationToken cancellationToken = default);

    /// <summary>True when the user already holds a non-closed account of this type and currency.</summary>
    Task<bool> ExistsOpenAsync(
        Guid userId,
        AccountType type,
        Currency currency,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// One keyset page of Active savings accounts not yet accrued on <paramref name="asOfUtc"/>'s
    /// date, ids only, ascending. Pass the last id of the previous page as
    /// <paramref name="afterId"/> (<c>null</c> for the first page). The query completes before
    /// returning, so no reader stays open while the caller locks and saves the page.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetDueSavingsAccountIdsAsync(
        DateTime asOfUtc,
        Guid? afterId,
        int take,
        CancellationToken cancellationToken = default);
}