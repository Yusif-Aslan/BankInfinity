// src/BankInfinity.Infrastructure/Persistence/Repositories/AccountRepository.cs
using System.Runtime.CompilerServices;
using BankInfinity.Application.Common.Exceptions;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BankInfinity.Infrastructure.Persistence.Repositories;

public sealed class AccountRepository(BankInfinityDbContext dbContext) : IAccountRepository
{
    public async Task<Account?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await dbContext.Accounts.FirstOrDefaultAsync(a => a.Id == id, cancellationToken).ConfigureAwait(false);

    public async Task AddAsync(Account aggregate, CancellationToken cancellationToken = default) =>
        await dbContext.Accounts.AddAsync(aggregate, cancellationToken).ConfigureAwait(false);

    public void Update(Account aggregate) => dbContext.Accounts.Update(aggregate);

    public void Remove(Account aggregate) => dbContext.Accounts.Remove(aggregate);

    public async Task<IReadOnlyList<Account>> GetForUpdateOrderedAsync(
        IReadOnlyCollection<Guid> accountIds,
        CancellationToken cancellationToken = default)
    {
        // Ascending-Id lock ordering is the non-negotiable deadlock-avoidance guarantee for
        // opposing concurrent transfers — always sort here regardless of argument order.
        var orderedIds = accountIds.Distinct().OrderBy(id => id).ToArray();

        // Acquire the row locks via raw SQL first (EF Core has no LINQ translation for a
        // locking clause), then load the entities through a normal EF query on the same
        // connection/transaction — which sees the rows already locked without re-requesting
        // the lock. Composing FromSql further to also select the mapped entity (owned
        // AccountNumber, ComplexProperty Balance with custom column names) hits real EF Core
        // translation gaps: the generated outer query falls back to default complex-type
        // column names ("Balance_Amount") instead of the ones configured in
        // AccountConfiguration ("Balance"), and system columns like xmin aren't included by
        // "SELECT *" at all. Splitting lock-acquisition from entity-loading sidesteps both.
        // Under RepeatableRead, contending for the same row's lock in this raw query is a
        // real and expected way for Postgres to report a serialization failure (40001) — it
        // isn't routed through DbContext.SaveChangesAsync, so UnitOfWork's translation there
        // never sees it. Translate it here too, or TransferFundsCommandHandler's
        // catch (ConcurrencyConflictException) never fires and this surfaces as a 500.
        try
        {
            await dbContext.Database
                .ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM "Accounts" WHERE "Id" = ANY({orderedIds}) ORDER BY "Id" FOR UPDATE""", cancellationToken)
                .ConfigureAwait(false);
        }
        catch (PostgresException ex) when (ex.SqlState is "40001" or "40P01")
        {
            throw new ConcurrencyConflictException("A serialization or deadlock failure occurred.", ex);
        }

        var accounts = await dbContext.Accounts
            .Where(a => orderedIds.Contains(a.Id))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return accounts.OrderBy(a => a.Id).ToList();
    }

    public async Task<Account?> GetByAccountNumberAsync(string accountNumber, CancellationToken cancellationToken = default) =>
        await dbContext.Accounts
            .FirstOrDefaultAsync(a => a.AccountNumber.Value == accountNumber, cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<Account>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await dbContext.Accounts
            .Where(a => a.UserId == userId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<bool> IsOwnedByAsync(Guid accountId, Guid userId, CancellationToken cancellationToken = default) =>
        await dbContext.Accounts
            .AnyAsync(a => a.Id == accountId && a.UserId == userId, cancellationToken)
            .ConfigureAwait(false);

    // batchSize governs how often the caller (AccrueDailyInterestCommandHandler) commits, not
    // the shape of this query — the underlying reader already streams row-by-row without
    // buffering the whole table.
    public async IAsyncEnumerable<Account> StreamActiveSavingsAccountsAsync(
        DateTime asOfUtc,
        int batchSize,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var query = dbContext.Accounts
            .Where(a => a.Type == AccountType.Savings && a.Status == AccountStatus.Active)
            .Where(a => a.LastInterestAccrualUtc == null || a.LastInterestAccrualUtc.Value.Date < asOfUtc.Date)
            .OrderBy(a => a.Id);

        await foreach (var account in query.AsAsyncEnumerable().WithCancellation(cancellationToken).ConfigureAwait(false))
            yield return account;
    }
}
