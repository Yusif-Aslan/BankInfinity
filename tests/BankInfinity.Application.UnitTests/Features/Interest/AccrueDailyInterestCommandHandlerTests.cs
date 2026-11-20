// tests/BankInfinity.Application.UnitTests/Features/Interest/AccrueDailyInterestCommandHandlerTests.cs
using BankInfinity.Application.Common.Interfaces.Messaging;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Messaging.IntegrationEvents;
using BankInfinity.Application.Features.Interest.Commands.AccrueDailyInterest;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Application.UnitTests.Features.Interest;

public class AccrueDailyInterestCommandHandlerTests
{
    private readonly IAccountRepository _accountRepository = Substitute.For<IAccountRepository>();
    private readonly ITransactionRepository _transactionRepository = Substitute.For<ITransactionRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IEventPublisher _eventPublisher = Substitute.For<IEventPublisher>();
    private readonly IDateTimeProvider _dateTimeProvider = Substitute.For<IDateTimeProvider>();
    private readonly ICorrelationIdAccessor _correlationIdAccessor = Substitute.For<ICorrelationIdAccessor>();
    private readonly ILogger<AccrueDailyInterestCommandHandler> _logger =
        Substitute.For<ILogger<AccrueDailyInterestCommandHandler>>();

    public AccrueDailyInterestCommandHandlerTests()
    {
        _dateTimeProvider.UtcNow.Returns(new DateTime(2026, 6, 15, 0, 5, 0, DateTimeKind.Utc));
        _correlationIdAccessor.CorrelationId.Returns("test-correlation-id");
    }

    private AccrueDailyInterestCommandHandler CreateHandler() => new(
        _accountRepository, _transactionRepository, _unitOfWork, _eventPublisher, _dateTimeProvider, _correlationIdAccessor, _logger);

    private static async IAsyncEnumerable<Account> ToAsyncEnumerable(IEnumerable<Account> accounts)
    {
        foreach (var account in accounts)
            yield return account;

        await Task.CompletedTask;
    }

    [Fact]
    public async Task Handle_AccountsWithPositiveInterest_CommitsAndPublishesPerAccount()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Savings, Currency.Usd, interestRate: 0.365m);
        account.Credit(Money.Create(1000m, Currency.Usd), "seed", null, TransactionType.Deposit);

        _accountRepository
            .StreamActiveSavingsAccountsAsync(Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ToAsyncEnumerable([account]));

        var result = await CreateHandler().Handle(new AccrueDailyInterestCommand(), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        await _transactionRepository.Received(1).AddAsync(Arg.Any<Transaction>(), Arg.Any<CancellationToken>());
        _accountRepository.Received(1).Update(account);
        await _unitOfWork.Received().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _eventPublisher.Received(1).PublishAsync(Arg.Any<InterestAppliedEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ZeroBalanceAccount_UpdatesButDoesNotAddTransactionOrPublish()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Savings, Currency.Usd, interestRate: 0.05m);

        _accountRepository
            .StreamActiveSavingsAccountsAsync(Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ToAsyncEnumerable([account]));

        var result = await CreateHandler().Handle(new AccrueDailyInterestCommand(), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        await _transactionRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, TestContext.Current.CancellationToken);
        await _eventPublisher.DidNotReceiveWithAnyArgs().PublishAsync<InterestAppliedEvent>(default!, TestContext.Current.CancellationToken);
        _accountRepository.Received(1).Update(account);
    }

    [Fact]
    public async Task Handle_NoEligibleAccounts_StillSucceedsWithFinalFlush()
    {
        _accountRepository
            .StreamActiveSavingsAccountsAsync(Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ToAsyncEnumerable([]));

        var result = await CreateHandler().Handle(new AccrueDailyInterestCommand(), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_NonSavingsAccountDefensivelyStreamed_SkipsWithoutThrowing()
    {
        // Should never happen — StreamActiveSavingsAccountsAsync filters by type — but the
        // handler defensively catches InterestNotApplicableException and keeps the batch moving.
        var checkingAccount = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);

        _accountRepository
            .StreamActiveSavingsAccountsAsync(Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ToAsyncEnumerable([checkingAccount]));

        var result = await CreateHandler().Handle(new AccrueDailyInterestCommand(), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        _accountRepository.DidNotReceive().Update(checkingAccount);
    }
}
