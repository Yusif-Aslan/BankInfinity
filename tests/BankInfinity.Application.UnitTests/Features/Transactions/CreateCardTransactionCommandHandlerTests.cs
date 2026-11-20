// tests/BankInfinity.Application.UnitTests/Features/Transactions/CreateCardTransactionCommandHandlerTests.cs
using BankInfinity.Application.Common.Interfaces.Categorization;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Transactions.Commands.CreateCardTransaction;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Application.UnitTests.Features.Transactions;

public class CreateCardTransactionCommandHandlerTests
{
    private readonly IAccountRepository _accountRepository = Substitute.For<IAccountRepository>();
    private readonly ITransactionRepository _transactionRepository = Substitute.For<ITransactionRepository>();
    private readonly ITransactionCategorizer _categorizer = Substitute.For<ITransactionCategorizer>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
    private readonly ILogger<CreateCardTransactionCommandHandler> _logger =
        Substitute.For<ILogger<CreateCardTransactionCommandHandler>>();

    private CreateCardTransactionCommandHandler CreateHandler() =>
        new(_accountRepository, _transactionRepository, _categorizer, _currentUser, _logger);

    [Fact]
    public async Task Handle_OwnerCreatesPurchase_DebitsAccountAndAppliesCategory()
    {
        var ownerId = Guid.NewGuid();
        var account = Account.Open(ownerId, AccountType.Checking, Currency.Usd);
        account.Credit(Money.Create(200m, Currency.Usd), "seed", null, TransactionType.Deposit);

        _currentUser.UserId.Returns(ownerId);
        _accountRepository.GetByIdAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);
        _categorizer.Categorize("Starbucks", 5.50m, TransactionType.CardPurchase).Returns(ExpenseCategory.Dining);

        var command = new CreateCardTransactionCommand(account.Id, 5.50m, "Starbucks", "key-1");
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Category.Should().Be(ExpenseCategory.Dining);
        account.Balance.Amount.Should().Be(194.50m);
        await _transactionRepository.Received(1).AddAsync(Arg.Any<Transaction>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_NonOwnerNonAdmin_ReturnsForbidden()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);

        _currentUser.UserId.Returns(Guid.NewGuid());
        _currentUser.IsInRole(UserRole.Admin).Returns(false);
        _accountRepository.GetByIdAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);

        var command = new CreateCardTransactionCommand(account.Id, 5m, "x", "key-1");
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    public async Task Handle_InsufficientFunds_ReturnsDomainMappedConflict()
    {
        var ownerId = Guid.NewGuid();
        var account = Account.Open(ownerId, AccountType.Checking, Currency.Usd);

        _currentUser.UserId.Returns(ownerId);
        _accountRepository.GetByIdAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);

        var command = new CreateCardTransactionCommand(account.Id, 10_000m, "x", "key-1");
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be(ErrorCodes.Transfer.InsufficientFunds);
    }

    [Fact]
    public async Task Handle_AccountNotFound_ReturnsNotFound()
    {
        _currentUser.UserId.Returns(Guid.NewGuid());
        _accountRepository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Account?)null);

        var command = new CreateCardTransactionCommand(Guid.NewGuid(), 5m, "x", "key-1");
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
    }
}
