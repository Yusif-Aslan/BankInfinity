// src/BankInfinity.Application/Common/Interfaces/Persistence/ITransactionRepository.cs
using BankInfinity.Application.Common.Models;
using BankInfinity.Domain.Entities;

namespace BankInfinity.Application.Common.Interfaces.Persistence;

public interface ITransactionRepository : IRepository<Transaction>
{
    Task AddRangeAsync(IEnumerable<Transaction> transactions, CancellationToken cancellationToken = default);

    /// <summary>
    /// Keyset-paginated history ordered by (CreatedAtUtc DESC, Id DESC), backed by the
    /// composite index of the same shape. Fetches limit+1 rows to determine HasMore
    /// without a second COUNT query.
    /// </summary>
    Task<(IReadOnlyList<Transaction> Items, bool HasMore)> GetHistoryPageAsync(
        Guid accountId,
        CursorPosition? cursor,
        int limit,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Transaction>> GetByTransferGroupIdAsync(
        Guid transferGroupId,
        CancellationToken cancellationToken = default);
}