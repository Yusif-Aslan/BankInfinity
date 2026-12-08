// src/BankInfinity.Infrastructure/Persistence/Repositories/CardRepository.cs
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using Microsoft.EntityFrameworkCore;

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

    public async Task<IReadOnlyList<Card>> GetNonTerminatedByAccountIdAsync(
        Guid accountId,
        CancellationToken cancellationToken = default) =>
        await dbContext.Cards
            .Where(c => c.AccountId == accountId && c.Status != CardStatus.Terminated)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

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
}
