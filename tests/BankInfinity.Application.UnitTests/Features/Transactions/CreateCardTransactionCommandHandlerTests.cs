// tests/BankInfinity.Application.UnitTests/Features/Transactions/CreateCardTransactionCommandHandlerTests.cs
using BankInfinity.Application.Common.Interfaces.Categorization;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Transactions.Commands.CreateCardTransaction;
using BankInfinity.Application.UnitTests.Features.Cards;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Application.UnitTests.Features.Transactions;

public class CreateCardTransactionCommandHandlerTests
{
    private readonly ICardRepository _cardRepository = Substitute.For<ICardRepository>();
    private readonly IAccountRepository _accountRepository = Substitute.For<IAccountRepository>();
    private readonly ITransactionRepository _transactionRepository = Substitute.For<ITransactionRepository>();
    private readonly ITransactionCategorizer _categorizer = Substitute.For<ITransactionCategorizer>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly ILogger<CreateCardTransactionCommandHandler> _logger =
        Substitute.For<ILogger<CreateCardTransactionCommandHandler>>();

    public CreateCardTransactionCommandHandlerTests() => _clock.UtcNow.Returns(CardTestData.Now.AddDays(1));

    private CreateCardTransactionCommandHandler CreateHandler() =>
        new(_cardRepository, _accountRepository, _transactionRepository, _categorizer, _currentUser, _clock, _logger);

    private (Account Account, Card Card) ArrangeOwnCard(decimal balance = 200m)
    {
        var holder = CardTestData.Holder();
        var account = Account.Open(holder.Id, AccountType.Checking, Currency.Pln);

        if (balance > 0m)
            account.Credit(Money.Create(balance, Currency.Pln), "seed", null, TransactionType.Deposit);

        var card = CardTestData.IssueCard(holder, account);

        _currentUser.UserId.Returns(holder.Id);
        _cardRepository.GetByIdAsync(card.Id, Arg.Any<CancellationToken>()).Returns(card);
        _cardRepository.GetForUpdateAsync(card.Id, Arg.Any<CancellationToken>()).Returns(card);
        _accountRepository
            .GetForUpdateOrderedAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == account.Id), Arg.Any<CancellationToken>())
            .Returns([account]);

        return (account, card);
    }

    [Fact]
    public async Task Handle_OwnerPaysWithActiveCard_DebitsLockedAccountAndLinksCard()
    {
        var (account, card) = ArrangeOwnCard();
        _categorizer.Categorize("Starbucks", 5.50m, TransactionType.CardPurchase).Returns(ExpenseCategory.Dining);

        var command = new CreateCardTransactionCommand(card.Id, 5.50m, "Starbucks", "key-1");
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Category.Should().Be(ExpenseCategory.Dining);
        result.Value.Description.Should().Be("Starbucks");
        result.Value.CardLast4.Should().Be(card.Last4);
        result.Value.AccountId.Should().Be(account.Id);
        account.Balance.Amount.Should().Be(194.50m);
        await _transactionRepository.Received(1).AddAsync(
            Arg.Is<Transaction>(t => t.CardId == card.Id && t.Type == TransactionType.CardPurchase),
            Arg.Any<CancellationToken>());
        _accountRepository.Received(1).Update(account);
        Received.InOrder(() =>
        {
            _accountRepository.GetForUpdateOrderedAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
            _cardRepository.GetForUpdateAsync(card.Id, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Handle_CardFrozenWhileWaitingForItsLock_ReturnsNotUsableAndAddsNoTransaction()
    {
        var (account, card) = ArrangeOwnCard();

        // The unlocked read sees an active card; the freeze commits before the lock is granted.
        _cardRepository.GetForUpdateAsync(card.Id, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            card.Freeze();
            return card;
        });

        var result = await CreateHandler().Handle(
            new CreateCardTransactionCommand(card.Id, 5m, "Shop", "key-1"),
            TestContext.Current.CancellationToken);

        result.Error!.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be(ErrorCodes.Card.NotUsable);
        account.Balance.Amount.Should().Be(200m);
        await _transactionRepository.DidNotReceive().AddAsync(Arg.Any<Transaction>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CardGoneOnceLocked_ReturnsCardNotFound()
    {
        var (account, card) = ArrangeOwnCard();
        _cardRepository.GetForUpdateAsync(card.Id, Arg.Any<CancellationToken>()).Returns((Card?)null);

        var result = await CreateHandler().Handle(
            new CreateCardTransactionCommand(card.Id, 5m, "Shop", "key-1"),
            TestContext.Current.CancellationToken);

        result.Error!.Code.Should().Be(ErrorCodes.Card.NotFound);
        account.Balance.Amount.Should().Be(200m);
    }

    [Theory]
    [InlineData(CardStatus.Frozen)]
    [InlineData(CardStatus.Terminated)]
    public async Task Handle_CardNotActive_ReturnsNotUsableConflict(CardStatus status)
    {
        var (account, card) = ArrangeOwnCard();

        if (status == CardStatus.Frozen)
            card.Freeze();
        else
            card.Terminate(CardTestData.Now);

        var result = await CreateHandler().Handle(
            new CreateCardTransactionCommand(card.Id, 5m, "Shop", "key-1"),
            TestContext.Current.CancellationToken);

        result.Error!.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be(ErrorCodes.Card.NotUsable);
        account.Balance.Amount.Should().Be(200m);
        await _transactionRepository.DidNotReceive().AddAsync(Arg.Any<Transaction>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ExpiredCard_ReturnsNotUsableConflict()
    {
        var (_, card) = ArrangeOwnCard();
        _clock.UtcNow.Returns(new DateTime(card.ExpiryYear, card.ExpiryMonth, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1));

        var result = await CreateHandler().Handle(
            new CreateCardTransactionCommand(card.Id, 5m, "Shop", "key-1"),
            TestContext.Current.CancellationToken);

        result.Error!.Code.Should().Be(ErrorCodes.Card.NotUsable);
    }

    [Fact]
    public async Task Handle_FrozenAccount_ReturnsAccountNotActive()
    {
        var (account, card) = ArrangeOwnCard();
        account.Freeze();

        var result = await CreateHandler().Handle(
            new CreateCardTransactionCommand(card.Id, 5m, "Shop", "key-1"),
            TestContext.Current.CancellationToken);

        result.Error!.Code.Should().Be(ErrorCodes.Account.NotActive);
    }

    [Fact]
    public async Task Handle_SomeoneElsesCard_ReturnsCardNotFoundWithoutLockingTheAccount()
    {
        var (_, card) = ArrangeOwnCard();
        _currentUser.UserId.Returns(Guid.NewGuid());

        var result = await CreateHandler().Handle(
            new CreateCardTransactionCommand(card.Id, 5m, "Shop", "key-1"),
            TestContext.Current.CancellationToken);

        result.Error!.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be(ErrorCodes.Card.NotFound);
        await _accountRepository.DidNotReceive().GetForUpdateOrderedAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UnknownCard_ReturnsCardNotFound()
    {
        _currentUser.UserId.Returns(Guid.NewGuid());

        var result = await CreateHandler().Handle(
            new CreateCardTransactionCommand(Guid.NewGuid(), 5m, "Shop", "key-1"),
            TestContext.Current.CancellationToken);

        result.Error!.Code.Should().Be(ErrorCodes.Card.NotFound);
    }

    [Fact]
    public async Task Handle_InsufficientFunds_ReturnsDomainMappedConflict()
    {
        var (_, card) = ArrangeOwnCard(balance: 0m);

        var result = await CreateHandler().Handle(
            new CreateCardTransactionCommand(card.Id, 10_000m, "Shop", "key-1"),
            TestContext.Current.CancellationToken);

        result.Error!.Code.Should().Be(ErrorCodes.Transfer.InsufficientFunds);
    }
}
