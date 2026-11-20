// src/BankInfinity.Infrastructure/Persistence/Repositories/TransactionRepository.cs
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BankInfinity.Infrastructure.Persistence.Repositories;

public sealed class TransactionRepository(BankInfinityDbContext dbContext) : ITransactionRepository
{
    public async Task<Transaction?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await dbContext.Transactions.FirstOrDefaultAsync(t => t.Id == id, cancellationToken).ConfigureAwait(false);

    public async Task AddAsync(Transaction aggregate, CancellationToken cancellationToken = default) =>
        await dbContext.Transactions.AddAsync(aggregate, cancellationToken).ConfigureAwait(false);

    public void Update(Transaction aggregate) => dbContext.Transactions.Update(aggregate);

    public void Remove(Transaction aggregate) => dbContext.Transactions.Remove(aggregate);

    public async Task AddRangeAsync(IEnumerable<Transaction> transactions, CancellationToken cancellationToken = default) =>
        await dbContext.Transactions.AddRangeAsync(transactions, cancellationToken).ConfigureAwait(false);

    public async Task<(IReadOnlyList<Transaction> Items, bool HasMore)> GetHistoryPageAsync(
        Guid accountId,
        CursorPosition? cursor,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Transactions.Where(t => t.AccountId == accountId);

        if (cursor is { } position)
        {
            query = query.Where(t =>
                t.CreatedAtUtc < position.CreatedAtUtc ||
                (t.CreatedAtUtc == position.CreatedAtUtc && t.Id < position.Id));
        }

        // Fetch limit+1 to compute HasMore without a second COUNT query.
        var page = await query
            .OrderByDescending(t => t.CreatedAtUtc)
            .ThenByDescending(t => t.Id)
            .Take(limit + 1)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var hasMore = page.Count > limit;
        var items = hasMore ? page.Take(limit).ToList() : page;

        return (items, hasMore);
    }

    public async Task<IReadOnlyList<Transaction>> GetByTransferGroupIdAsync(
        Guid transferGroupId,
        CancellationToken cancellationToken = default) =>
        await dbContext.Transactions
            .Where(t => t.TransferGroupId == transferGroupId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
}
