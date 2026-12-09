// src/BankInfinity.Infrastructure/Persistence/Initialization/DemoDataSeeder.cs
using BankInfinity.Application.Common.Constants;
using BankInfinity.Application.Common.Interfaces.Cards;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Domain.Common;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BankInfinity.Infrastructure.Persistence.Initialization;

/// <summary>
/// Creates the <see cref="DemoDataCatalog"/> customers through the same aggregate methods the
/// use cases call, keyed by their emails, so it can run on every start. It writes nothing but
/// rows in this database: no outbox messages, hence no emails to the non-existent addresses.
/// </summary>
public sealed class DemoDataSeeder(
    BankInfinityDbContext dbContext,
    IUserRepository userRepository,
    IAccountRepository accountRepository,
    ITransactionRepository transactionRepository,
    ICardRepository cardRepository,
    ICardAuditEventRepository cardAuditEventRepository,
    ICardNumberGenerator cardNumberGenerator,
    ICardDataProtector cardDataProtector,
    IPasswordHasher passwordHasher,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    IOptions<DemoDataOptions> options,
    ILogger<DemoDataSeeder> logger)
{
    private const int MaxCardNumberAttempts = 5;

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        await DatabaseInitializationLock.AcquireAsync(dbContext, cancellationToken).ConfigureAwait(false);

        var piotr = await userRepository.GetByEmailAsync(DemoDataCatalog.Piotr.Email, cancellationToken).ConfigureAwait(false);
        var anna = await userRepository.GetByEmailAsync(DemoDataCatalog.Anna.Email, cancellationToken).ConfigureAwait(false);
        var ewa = await userRepository.GetByEmailAsync(DemoDataCatalog.Ewa.Email, cancellationToken).ConfigureAwait(false);

        if (piotr is not null && anna is not null && ewa is not null)
            return;

        var now = clock.UtcNow;
        var run = new SeedRun(now, now.Date.AddDays(-DemoDataCatalog.HistoryDays), passwordHasher.Hash(options.Value.Password));

        Account? piotrChecking = null;

        if (piotr is null)
            piotrChecking = await SeedPiotrAsync(run, cancellationToken).ConfigureAwait(false);

        if (anna is null)
        {
            piotrChecking ??= await LockPiotrCheckingAsync(piotr!, cancellationToken).ConfigureAwait(false);
            await SeedAnnaAsync(run, piotrChecking, cancellationToken).ConfigureAwait(false);
        }

        if (ewa is null)
            await SeedEwaAsync(run, cancellationToken).ConfigureAwait(false);

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Only after the last SaveChanges: a later save would write the tracked, current
        // timestamps back over the back-dated ones.
        await run.BackdateAsync(dbContext, cancellationToken).ConfigureAwait(false);

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        logger.LogInformation("Demo data seeded: {CreatedUserCount} demo users created", run.CreatedUserCount);
    }

    private async Task<Account> SeedPiotrAsync(SeedRun run, CancellationToken cancellationToken)
    {
        var joinedAt = run.At(DemoDataCatalog.PiotrJoinedAt);
        var piotr = await AddActiveCustomerAsync(DemoDataCatalog.Piotr, run, joinedAt, cancellationToken).ConfigureAwait(false);

        var checking = await OpenAccountAsync(piotr, AccountType.Checking, Currency.Pln, 0m, run, joinedAt, cancellationToken).ConfigureAwait(false);

        var opening = DemoDataCatalog.PiotrOpeningDeposit;
        var deposit = checking.Credit(Money.Create(opening.Amount, Currency.Pln), opening.Description, null, TransactionType.Deposit);
        await AddEntriesAsync(run, run.At(opening.At), opening.Category, cancellationToken, (checking, deposit)).ConfigureAwait(false);

        return checking;
    }

    /// <summary>Piotr was seeded by an earlier run; his account is locked like any other transfer party.</summary>
    private async Task<Account> LockPiotrCheckingAsync(User piotr, CancellationToken cancellationToken)
    {
        var accounts = await accountRepository.GetByUserIdAsync(piotr.Id, cancellationToken).ConfigureAwait(false);

        var checking = accounts.FirstOrDefault(a =>
                a.Type == AccountType.Checking && a.Balance.Currency == Currency.Pln && a.Status == AccountStatus.Active)
            ?? throw new InvalidOperationException("The demo user Piotr has no active PLN checking account to transfer with.");

        var locked = await accountRepository.GetForUpdateOrderedAsync([checking.Id], cancellationToken).ConfigureAwait(false);

        return locked.Single();
    }

    private async Task SeedAnnaAsync(SeedRun run, Account piotrChecking, CancellationToken cancellationToken)
    {
        var joinedAt = run.At(DemoDataCatalog.AnnaJoinedAt);
        var anna = await AddActiveCustomerAsync(DemoDataCatalog.Anna, run, joinedAt, cancellationToken).ConfigureAwait(false);

        var accounts = new Dictionary<DemoAccount, Account>
        {
            [DemoAccount.AnnaCheckingPln] = await OpenAccountAsync(anna, AccountType.Checking, Currency.Pln, 0m, run, joinedAt, cancellationToken).ConfigureAwait(false),
            [DemoAccount.AnnaSavingsPln] = await OpenAccountAsync(anna, AccountType.Savings, Currency.Pln, DemoDataCatalog.SavingsInterestRate, run, joinedAt, cancellationToken).ConfigureAwait(false),
            [DemoAccount.AnnaCheckingEur] = await OpenAccountAsync(anna, AccountType.Checking, Currency.Eur, 0m, run, joinedAt, cancellationToken).ConfigureAwait(false),
            [DemoAccount.PiotrCheckingPln] = piotrChecking
        };

        var card = await IssueCardAsync(anna, accounts[DemoAccount.AnnaCheckingPln], run, cancellationToken).ConfigureAwait(false);

        foreach (var entry in DemoDataCatalog.AnnaLedger.OrderBy(e => e.At))
        {
            var account = accounts[entry.Account];
            var amount = Money.Create(entry.Amount, account.Balance.Currency);
            var at = run.At(entry.At);

            switch (entry.Kind)
            {
                case DemoEntryKind.Deposit:
                    await AddEntriesAsync(run, at, entry.Category, cancellationToken,
                        (account, account.Credit(amount, entry.Description, null, TransactionType.Deposit))).ConfigureAwait(false);
                    break;

                case DemoEntryKind.CardPayment:
                    await AddEntriesAsync(run, at, entry.Category, cancellationToken,
                        (account, account.DebitByCard(card, amount, entry.Description, run.Now))).ConfigureAwait(false);
                    break;

                case DemoEntryKind.TransferToPiotr:
                    await TransferAsync(run, account, piotrChecking, amount, entry, at, cancellationToken).ConfigureAwait(false);
                    break;

                case DemoEntryKind.TransferFromPiotr:
                    await TransferAsync(run, piotrChecking, account, amount, entry, at, cancellationToken).ConfigureAwait(false);
                    break;

                default:
                    throw new InvalidOperationException($"Unknown demo entry kind {entry.Kind}.");
            }
        }
    }

    private async Task SeedEwaAsync(SeedRun run, CancellationToken cancellationToken)
    {
        var ewa = User.Register(
            DemoDataCatalog.Ewa.FullName,
            EmailAddress.Create(DemoDataCatalog.Ewa.Email),
            run.PasswordHash,
            TermsOfService.CurrentVersion,
            run.Now);

        ewa.VerifyEmail();

        await userRepository.AddAsync(ewa, cancellationToken).ConfigureAwait(false);
        run.CreatedUserCount++;
    }

    private async Task<User> AddActiveCustomerAsync(DemoCustomer customer, SeedRun run, DateTime joinedAt, CancellationToken cancellationToken)
    {
        var user = User.Register(
            customer.FullName,
            EmailAddress.Create(customer.Email),
            run.PasswordHash,
            TermsOfService.CurrentVersion,
            joinedAt);

        user.VerifyEmail();
        user.ApproveKyc();

        await userRepository.AddAsync(user, cancellationToken).ConfigureAwait(false);
        run.CreatedUserCount++;
        run.Backdate(user, joinedAt);

        return user;
    }

    private async Task<Account> OpenAccountAsync(
        User owner,
        AccountType type,
        Currency currency,
        decimal interestRate,
        SeedRun run,
        DateTime openedAt,
        CancellationToken cancellationToken)
    {
        var account = Account.Open(owner.Id, type, currency, interestRate);

        await accountRepository.AddAsync(account, cancellationToken).ConfigureAwait(false);
        run.Backdate(account, openedAt);

        return account;
    }

    private async Task<Card> IssueCardAsync(User holder, Account account, SeedRun run, CancellationToken cancellationToken)
    {
        var issuedAt = run.At(DemoDataCatalog.AnnaCardIssuedAt);
        var pan = await ProtectUniqueCardNumberAsync(cancellationToken).ConfigureAwait(false);
        var card = Card.Issue(account, holder, pan, nonTerminatedCardsOnAccount: 0, issuedAt);

        await cardRepository.AddAsync(card, cancellationToken).ConfigureAwait(false);
        await cardAuditEventRepository
            .AddAsync(CardAuditEvent.Record(card.Id, holder.Id, CardAuditAction.Issued, ipAddress: null, issuedAt), cancellationToken)
            .ConfigureAwait(false);

        run.Backdate(card, issuedAt);

        return card;
    }

    private async Task<ProtectedPan> ProtectUniqueCardNumberAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxCardNumberAttempts; attempt++)
        {
            var pan = cardDataProtector.Protect(cardNumberGenerator.Generate());

            if (!await cardRepository.ExistsByPanHashAsync(pan.Hash, cancellationToken).ConfigureAwait(false))
                return pan;
        }

        throw new InvalidOperationException("No unused card number could be generated for the demo card.");
    }

    /// <summary>The money movement of <c>TransferFundsCommandHandler</c>: one debit, one credit, a shared group id.</summary>
    private Task TransferAsync(
        SeedRun run,
        Account sender,
        Account receiver,
        Money amount,
        DemoLedgerEntry entry,
        DateTime at,
        CancellationToken cancellationToken)
    {
        var transferGroupId = Guid.CreateVersion7();

        var debitLeg = sender.Debit(amount, entry.Description, transferGroupId, TransactionType.TransferOut);
        var creditLeg = receiver.Credit(amount, entry.Description, transferGroupId, TransactionType.TransferIn);

        return AddEntriesAsync(run, at, entry.Category, cancellationToken, (sender, debitLeg), (receiver, creditLeg));
    }

    private async Task AddEntriesAsync(
        SeedRun run,
        DateTime at,
        ExpenseCategory category,
        CancellationToken cancellationToken,
        params (Account Account, Transaction Entry)[] entries)
    {
        foreach (var (account, entry) in entries)
        {
            entry.ApplyCategory(category);
            run.Backdate(entry, at);
            run.RecordActivity(account, at);
        }

        await transactionRepository.AddRangeAsync(entries.Select(e => e.Entry), cancellationToken).ConfigureAwait(false);
    }

    private sealed class SeedRun(DateTime now, DateTime origin, string passwordHash)
    {
        private readonly List<(AuditableEntity Entity, DateTime CreatedAtUtc)> _backdated = [];
        private readonly Dictionary<Account, DateTime> _lastActivity = [];

        public DateTime Now { get; } = now;

        public string PasswordHash { get; } = passwordHash;

        public int CreatedUserCount { get; set; }

        public DateTime At(TimeSpan offset) => origin + offset;

        public void Backdate(AuditableEntity entity, DateTime createdAtUtc) => _backdated.Add((entity, createdAtUtc));

        public void RecordActivity(Account account, DateTime at) => _lastActivity[account] = at;

        /// <summary>
        /// In the order the entities were created, which is chronological. An account's update time
        /// becomes its last entry; accounts that existed before this run keep theirs.
        /// </summary>
        public async Task BackdateAsync(BankInfinityDbContext dbContext, CancellationToken cancellationToken)
        {
            foreach (var (entity, createdAtUtc) in _backdated)
            {
                var updatedAtUtc = entity is Account account && _lastActivity.TryGetValue(account, out var lastActivity)
                    ? lastActivity
                    : createdAtUtc;

                var affected = entity switch
                {
                    User => await BackdateAsync(dbContext.Users, entity.Id, createdAtUtc, updatedAtUtc, cancellationToken).ConfigureAwait(false),
                    Account => await BackdateAsync(dbContext.Accounts, entity.Id, createdAtUtc, updatedAtUtc, cancellationToken).ConfigureAwait(false),
                    Card => await BackdateAsync(dbContext.Cards, entity.Id, createdAtUtc, updatedAtUtc, cancellationToken).ConfigureAwait(false),
                    Transaction => await BackdateAsync(dbContext.Transactions, entity.Id, createdAtUtc, updatedAtUtc, cancellationToken).ConfigureAwait(false),
                    _ => throw new InvalidOperationException($"{entity.GetType().Name} is not back-dated by the demo seeder.")
                };

                if (affected != 1)
                    throw new InvalidOperationException($"Back-dating {entity.GetType().Name} {entity.Id} affected {affected} rows.");
            }
        }

        private static Task<int> BackdateAsync<TEntity>(
            DbSet<TEntity> set,
            Guid id,
            DateTime createdAtUtc,
            DateTime updatedAtUtc,
            CancellationToken cancellationToken)
            where TEntity : AuditableEntity =>
            set.Where(e => e.Id == id)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(e => e.CreatedAtUtc, createdAtUtc)
                        .SetProperty(e => e.UpdatedAtUtc, updatedAtUtc),
                    cancellationToken);
    }
}
