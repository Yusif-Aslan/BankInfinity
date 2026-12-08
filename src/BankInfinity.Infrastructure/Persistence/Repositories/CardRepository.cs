// src/BankInfinity.Infrastructure/Persistence/Repositories/CardRepository.cs
using BankInfinity.Application.Common.Exceptions;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BankInfinity.Infrastructure.Persistence.Repositories;

public sealed class CardRepository(BankInfinityDbContext dbContext) : ICardRepository
{
    public async Task<Card?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await dbContext.Cards.FirstOrDefaultAsync(c => c.Id == id, cancellationToken).ConfigureAwait(false);

    public async Task AddAsync(Card aggregate, CancellationToken cancellationToken = default) =>
        await dbContext.Cards.AddAsync(aggregate, cancellationToken).ConfigureAwait(false);

    public void Update(Card aggregate) => dbContext.Cards.Update(aggregate);

    public void Remove(Card aggregate) => dbContext.Cards.Remove(aggregate);

    public async Task<IReadOnlyList<Card>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await dbContext.Cards
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderBy(c => c.CreatedAtUtc)
            .ThenBy(c => c.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<Card?> GetForUpdateAsync(Guid cardId, CancellationToken cancellationToken = default)
    {
        // Lock first via raw SQL, then load through EF on the same transaction — the same split
        // AccountRepository.GetForUpdateOrderedAsync uses, since EF Core has no locking clause.
        await LockAsync($"""SELECT 1 FROM "Cards" WHERE "Id" = {cardId} FOR UPDATE""", cancellationToken).ConfigureAwait(false);

        // A tracking query hands back an already tracked instance without refreshing its values,
        // so a card read before the lock would still show the state from before the wait.
        var tracked = dbContext.ChangeTracker.Entries<Card>().FirstOrDefault(e => e.Entity.Id == cardId);

        if (tracked is null)
            return await dbContext.Cards.FirstOrDefaultAsync(c => c.Id == cardId, cancellationToken).ConfigureAwait(false);

        await tracked.ReloadAsync(cancellationToken).ConfigureAwait(false);

        return tracked.State == EntityState.Detached ? null : tracked.Entity;
    }

    public async Task<IReadOnlyList<Card>> GetNonTerminatedByAccountIdForUpdateAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        var terminated = nameof(CardStatus.Terminated);

        await LockAsync(
                $"""SELECT 1 FROM "Cards" WHERE "AccountId" = {accountId} AND "Status" <> {terminated} ORDER BY "Id" FOR UPDATE""",
                cancellationToken)
            .ConfigureAwait(false);

        return await dbContext.Cards
            .Where(c => c.AccountId == accountId && c.Status != CardStatus.Terminated)
            .OrderBy(c => c.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<int> CountNonTerminatedByAccountIdAsync(Guid accountId, CancellationToken cancellationToken = default) =>
        await dbContext.Cards
            .CountAsync(c => c.AccountId == accountId && c.Status != CardStatus.Terminated, cancellationToken)
            .ConfigureAwait(false);

    public async Task<bool> ExistsByPanHashAsync(byte[] panHash, CancellationToken cancellationToken = default) =>
        await dbContext.Cards
            .AnyAsync(c => c.PanHash == panHash, cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyDictionary<Guid, string>> GetLast4ByIdsAsync(
        IReadOnlyCollection<Guid> cardIds,
        CancellationToken cancellationToken = default) =>
        await dbContext.Cards
            .AsNoTracking()
            .Where(c => cardIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Last4, cancellationToken)
            .ConfigureAwait(false);

    private async Task LockAsync(FormattableString sql, CancellationToken cancellationToken)
    {
        // The lock query bypasses SaveChangesAsync, so UnitOfWork never sees its serialization or
        // deadlock failures; translate them here as AccountRepository does.
        try
        {
            await dbContext.Database.ExecuteSqlInterpolatedAsync(sql, cancellationToken).ConfigureAwait(false);
        }
        catch (PostgresException ex) when (ex.SqlState is "40001" or "40P01")
        {
            throw new ConcurrencyConflictException("A serialization or deadlock failure occurred.", ex);
        }
    }
}
