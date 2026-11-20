// tests/BankInfinity.Application.UnitTests/Features/Accounts/DepositFundsCommandHandlerTests.cs
using BankInfinity.Application.Common.Interfaces.Categorization;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Accounts.Commands.DepositFunds;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Application.UnitTests.Features.Accounts;

public class DepositFundsCommandHandlerTests
{
    private readonly IAccountRepository _accountRepository = Substitute.For<IAccountRepository>();
    private readonly ITransactionRepository _transactionRepository = Substitute.For<ITransactionRepository>();
    private readonly ITransactionCategorizer _categorizer = Substitute.For<ITransactionCategorizer>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
    private readonly ILogger<DepositFundsCommandHandler> _logger = Substitute.For<ILogger<DepositFundsCommandHandler>>();

    public DepositFundsCommandHandlerTests()
    {
        _categorizer.Categorize(Arg.Any<string>(), Arg.Any<decimal>(), TransactionType.Deposit).Returns(ExpenseCategory.Other);
    }

    private DepositFundsCommandHandler CreateHandler() =>
        new(_accountRepository, _transactionRepository, _categorizer, _currentUser, _logger);

    private Account ArrangeLockedAccount()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);
        _accountRepository
            .GetForUpdateOrderedAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == account.Id), Arg.Any<CancellationToken>())
            .Returns([account]);
        return account;
    }

    [Fact]
    public async Task Handle_Admin_CreditsAccountUnderLockAndRecordsDeposit()
    {
        _currentUser.IsInRole(UserRole.Admin).Returns(true);
        var account = ArrangeLockedAccount();

        var result = await CreateHandler().Handle(
            new DepositFundsCommand(account.Id, 250.75m, "Cash deposit", "key-1"),
            TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Type.Should().Be(TransactionType.Deposit);
        result.Value.BalanceAfter.Should().Be(250.75m);
        account.Balance.Amount.Should().Be(250.75m);
        await _transactionRepository.Received(1).AddAsync(
            Arg.Is<Transaction>(t => t.Type == TransactionType.Deposit && t.Amount.Amount == 250.75m),
            Arg.Any<CancellationToken>());
        _accountRepository.Received(1).Update(account);
    }

    [Fact]
    public async Task Handle_NonAdmin_IsForbiddenAndTouchesNothing()
    {
        _currentUser.IsInRole(UserRole.Admin).Returns(false);

        var result = await CreateHandler().Handle(
            new DepositFundsCommand(Guid.NewGuid(), 100m, "Cash deposit", "key-1"),
            TestContext.Current.CancellationToken);

        result.Error!.Type.Should().Be(ErrorType.Forbidden);
        await _accountRepository.DidNotReceiveWithAnyArgs().GetForUpdateOrderedAsync(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Handle_UnknownAccount_ReturnsNotFound()
    {
        _currentUser.IsInRole(UserRole.Admin).Returns(true);
        _accountRepository
            .GetForUpdateOrderedAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Account>());

        var result = await CreateHandler().Handle(
            new DepositFundsCommand(Guid.NewGuid(), 100m, "Cash deposit", "key-1"),
            TestContext.Current.CancellationToken);

        result.Error!.Code.Should().Be(ErrorCodes.Account.NotFound);
    }

    [Fact]
    public async Task Handle_FrozenAccount_IsRejected()
    {
        _currentUser.IsInRole(UserRole.Admin).Returns(true);
        var account = ArrangeLockedAccount();
        account.Freeze();

        var result = await CreateHandler().Handle(
            new DepositFundsCommand(account.Id, 100m, "Cash deposit", "key-1"),
            TestContext.Current.CancellationToken);

        result.Error!.Code.Should().Be(ErrorCodes.Account.NotActive);
        account.Balance.Amount.Should().Be(0m);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1_000_000.01)]
    [InlineData(10.001)]
    public void Validator_RejectsBadAmounts(double amount)
    {
        var result = new DepositFundsCommandValidator().Validate(
            new DepositFundsCommand(Guid.NewGuid(), (decimal)amount, "Cash deposit", "key-1"));

        result.IsValid.Should().BeFalse();
    }
}
