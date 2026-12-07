// tests/BankInfinity.Application.UnitTests/Features/Interest/AccrueDailyInterestCommandHandlerTests.cs
using BankInfinity.Application.Common.Exceptions;
using BankInfinity.Application.Common.Interfaces.Messaging;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Messaging.IntegrationEvents;
using BankInfinity.Application.Features.Interest.Commands.AccrueDailyInterest;
using BankInfinity.Application.UnitTests.TestSupport;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Application.UnitTests.Features.Interest;

public class AccrueDailyInterestCommandHandlerTests
{
    // 1000 * 0.365 / 365 = exactly 1.00 per day.
    private const decimal SeedBalance = 1000m;
    private const decimal InterestRate = 0.365m;

    private readonly IAccountRepository _accountRepository = Substitute.For<IAccountRepository>();
    private readonly ITransactionRepository _transactionRepository = Substitute.For<ITransactionRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IEventPublisher _eventPublisher = Substitute.For<IEventPublisher>();
    private readonly IDateTimeProvider _dateTimeProvider = Substitute.For<IDateTimeProvider>();
    private readonly ICorrelationIdAccessor _correlationIdAccessor = Substitute.For<ICorrelationIdAccessor>();
    private readonly ILogger<AccrueDailyInterestCommandHandler> _logger =
        Substitute.For<ILogger<AccrueDailyInterestCommandHandler>>();
    private readonly List<FakeTransactionScope> _transactionScopes = [];

    public AccrueDailyInterestCommandHandlerTests()
    {
        _dateTimeProvider.UtcNow.Returns(new DateTime(2026, 6, 15, 0, 5, 0, DateTimeKind.Utc));
        _correlationIdAccessor.CorrelationId.Returns("test-correlation-id");

        _unitOfWork
            .BeginTransactionAsync(Arg.Any<System.Data.IsolationLevel>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                var scope = new FakeTransactionScope();
                _transactionScopes.Add(scope);
                return Task.FromResult<ITransactionScope>(scope);
            });
    }

    private AccrueDailyInterestCommandHandler CreateHandler() => new(
        _accountRepository, _transactionRepository, _unitOfWork, _eventPublisher, _dateTimeProvider, _correlationIdAccessor, _logger);

    private static Account FundedSavingsAccount(decimal balance = SeedBalance)
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Savings, Currency.Usd, InterestRate);

        if (balance > 0)
            account.Credit(Money.Create(balance, Currency.Usd), "seed", null, TransactionType.Deposit);

        return account;
    }

    private void SetupDuePages(params Account[][] pages)
    {
        var idPages = pages
            .Select(page => (IReadOnlyList<Guid>)page.Select(a => a.Id).ToList())
            .Append([])
            .ToArray();

        _accountRepository
            .GetDueSavingsAccountIdsAsync(Arg.Any<DateTime>(), Arg.Any<Guid?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(idPages[0], idPages[1..]);
    }

    private void SetupLockedAccounts(IEnumerable<Account> accounts, Func<IReadOnlyCollection<Guid>, bool>? failWhen = null)
    {
        var byId = accounts.ToDictionary(a => a.Id);

        _accountRepository
            .GetForUpdateOrderedAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var ids = call.Arg<IReadOnlyCollection<Guid>>();

                if (failWhen?.Invoke(ids) == true)
                {
                    return Task.FromException<IReadOnlyList<Account>>(
                        new ConcurrencyConflictException("A serialization or deadlock failure occurred."));
                }

                IReadOnlyList<Account> locked = ids.Where(byId.ContainsKey).Order().Select(id => byId[id]).ToList();
                return Task.FromResult(locked);
            });
    }

    private List<(LogLevel Level, string Message)> LoggedEntries() =>
        _logger.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(ILogger.Log))
            .Select(call => call.GetArguments())
            .Select(args => ((LogLevel)args[0]!, args[2]?.ToString() ?? string.Empty))
            .ToList();

    [Fact]
    public async Task Handle_DueAccountWithPositiveInterest_WritesEventInsideThePageTransactionThenCommits()
    {
        var account = FundedSavingsAccount();
        SetupDuePages([account]);
        SetupLockedAccounts([account]);

        var result = await CreateHandler().Handle(new AccrueDailyInterestCommand(), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        account.Balance.Amount.Should().Be(1001m);
        await _transactionRepository.Received(1).AddAsync(Arg.Any<Transaction>(), Arg.Any<CancellationToken>());
        _accountRepository.Received(1).Update(account);
        _transactionScopes.Should().ContainSingle().Which.Committed.Should().BeTrue();

        Received.InOrder(() =>
        {
            _eventPublisher.PublishAsync(
                Arg.Is<InterestAppliedEvent>(e => e.AccountId == account.Id && e.InterestAmount == 1m),
                Arg.Any<CancellationToken>());
            _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Handle_ZeroBalanceAccount_MarksAccruedButAddsNoTransactionOrEvent()
    {
        var account = FundedSavingsAccount(balance: 0m);
        SetupDuePages([account]);
        SetupLockedAccounts([account]);

        var result = await CreateHandler().Handle(new AccrueDailyInterestCommand(), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        account.LastInterestAccrualUtc.Should().NotBeNull();
        _accountRepository.Received(1).Update(account);
        await _transactionRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, TestContext.Current.CancellationToken);
        await _eventPublisher.DidNotReceiveWithAnyArgs().PublishAsync<InterestAppliedEvent>(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Handle_NoDueAccounts_StartsNoTransactionAndLogsInformationSummary()
    {
        SetupDuePages();

        var result = await CreateHandler().Handle(new AccrueDailyInterestCommand(), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        await _unitOfWork.DidNotReceiveWithAnyArgs().BeginTransactionAsync(default, TestContext.Current.CancellationToken);
        LoggedEntries().Should().ContainSingle(e => e.Level == LogLevel.Information && e.Message.Contains("0 accounts credited"));
    }

    [Fact]
    public async Task Handle_AccountFrozenBetweenIdQueryAndLock_IsSkipped()
    {
        var account = FundedSavingsAccount();
        account.Freeze();
        SetupDuePages([account]);
        SetupLockedAccounts([account]);

        var result = await CreateHandler().Handle(new AccrueDailyInterestCommand(), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        account.Balance.Amount.Should().Be(SeedBalance);
        _accountRepository.DidNotReceive().Update(account);
        await _transactionRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, TestContext.Current.CancellationToken);
        _transactionScopes.Should().ContainSingle().Which.Committed.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_SaveChangesFailsForFirstPage_ProcessesSecondPageAndLogsFailedRange()
    {
        var firstPage = new[] { FundedSavingsAccount(), FundedSavingsAccount() };
        var secondPage = new[] { FundedSavingsAccount() };
        SetupDuePages(firstPage, secondPage);
        SetupLockedAccounts(firstPage.Concat(secondPage));

        // Calls in order: first page, second page, retry of the first page.
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(
            _ => Task.FromException<int>(new InvalidOperationException("save failed")),
            _ => Task.FromResult(1),
            _ => Task.FromException<int>(new InvalidOperationException("save failed")));

        var result = await CreateHandler().Handle(new AccrueDailyInterestCommand(), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();

        _transactionScopes.Should().HaveCount(3);
        _transactionScopes[0].RolledBack.Should().BeTrue();
        _transactionScopes[0].Committed.Should().BeFalse();
        _transactionScopes[1].Committed.Should().BeTrue();
        _transactionScopes[2].RolledBack.Should().BeTrue();
        _transactionScopes[2].Committed.Should().BeFalse();

        // The first page's outbox rows were written inside transactions that rolled back, and the
        // change tracker is cleared after every page, so none of them survives.
        _unitOfWork.Received(3).ClearTrackedChanges();
        await _eventPublisher.Received(1).PublishAsync(
            Arg.Is<InterestAppliedEvent>(e => e.AccountId == secondPage[0].Id),
            Arg.Any<CancellationToken>());

        var failedRange = $"{firstPage[0].Id}..{firstPage[1].Id}";
        var logged = LoggedEntries();
        logged.Should().Contain(e => e.Level == LogLevel.Warning && e.Message.Contains(failedRange));
        logged.Should().ContainSingle(e => e.Level == LogLevel.Error)
            .Which.Message.Should().Contain("1 pages still failing").And.Contain(failedRange);
    }

    [Fact]
    public async Task Handle_FirstAttemptOfPageFailsAndRetrySucceeds_CreditsAllAccountsWithoutErrorSummary()
    {
        var firstPage = new[] { FundedSavingsAccount(), FundedSavingsAccount() };
        var secondPage = new[] { FundedSavingsAccount() };
        SetupDuePages(firstPage, secondPage);

        var firstPageAttempts = 0;
        SetupLockedAccounts(
            firstPage.Concat(secondPage),
            failWhen: ids => ids.Contains(firstPage[0].Id) && firstPageAttempts++ == 0);

        var result = await CreateHandler().Handle(new AccrueDailyInterestCommand(), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();

        firstPage.Concat(secondPage).Should().OnlyContain(a => a.Balance.Amount == 1001m);
        await _transactionRepository.Received(3).AddAsync(Arg.Any<Transaction>(), Arg.Any<CancellationToken>());
        await _eventPublisher.Received(3).PublishAsync(Arg.Any<InterestAppliedEvent>(), Arg.Any<CancellationToken>());

        _transactionScopes.Should().HaveCount(3);
        _transactionScopes[0].RolledBack.Should().BeTrue();
        _transactionScopes[1].Committed.Should().BeTrue();
        _transactionScopes[2].Committed.Should().BeTrue();

        var logged = LoggedEntries();
        logged.Should().NotContain(e => e.Level == LogLevel.Error);
        logged.Should().ContainSingle(e => e.Level == LogLevel.Information && e.Message.Contains("3 accounts credited"));
    }
}
