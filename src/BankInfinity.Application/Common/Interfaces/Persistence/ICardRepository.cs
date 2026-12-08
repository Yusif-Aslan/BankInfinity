// src/BankInfinity.Application/Common/Interfaces/Persistence/ICardRepository.cs
using BankInfinity.Domain.Entities;

namespace BankInfinity.Application.Common.Interfaces.Persistence;

public interface ICardRepository : IRepository<Card>
{
    Task<IReadOnlyList<Card>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Loads the card under a <c>SELECT … FOR UPDATE</c> row lock; must run inside a transaction.
    /// An instance already tracked by this context is reloaded, so the result is the state
    /// committed when the lock was granted. Lock order rules: see <see cref="IAccountRepository"/>.
    /// </summary>
    Task<Card?> GetForUpdateAsync(Guid cardId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Active and frozen cards of the account under a <c>SELECT … FOR UPDATE</c> row lock,
    /// taken in ascending <c>Id</c> order. Lock the account first (see <see cref="IAccountRepository"/>).
    /// </summary>
    Task<IReadOnlyList<Card>> GetNonTerminatedByAccountIdForUpdateAsync(Guid accountId, CancellationToken cancellationToken = default);

    Task<int> CountNonTerminatedByAccountIdAsync(Guid accountId, CancellationToken cancellationToken = default);

    Task<bool> ExistsByPanHashAsync(byte[] panHash, CancellationToken cancellationToken = default);

    /// <summary>Last four digits keyed by card id; ids with no card are absent from the result.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetLast4ByIdsAsync(
        IReadOnlyCollection<Guid> cardIds,
        CancellationToken cancellationToken = default);
}
