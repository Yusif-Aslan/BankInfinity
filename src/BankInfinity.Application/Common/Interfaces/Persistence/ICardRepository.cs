// src/BankInfinity.Application/Common/Interfaces/Persistence/ICardRepository.cs
using BankInfinity.Domain.Entities;

namespace BankInfinity.Application.Common.Interfaces.Persistence;

public interface ICardRepository : IRepository<Card>
{
    Task<IReadOnlyList<Card>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Active and frozen cards of the account, tracked for update.</summary>
    Task<IReadOnlyList<Card>> GetNonTerminatedByAccountIdAsync(Guid accountId, CancellationToken cancellationToken = default);

    Task<int> CountNonTerminatedByAccountIdAsync(Guid accountId, CancellationToken cancellationToken = default);

    Task<bool> ExistsByPanHashAsync(byte[] panHash, CancellationToken cancellationToken = default);

    /// <summary>Last four digits keyed by card id; ids with no card are absent from the result.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetLast4ByIdsAsync(
        IReadOnlyCollection<Guid> cardIds,
        CancellationToken cancellationToken = default);
}
