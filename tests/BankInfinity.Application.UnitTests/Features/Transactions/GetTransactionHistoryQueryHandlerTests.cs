// tests/BankInfinity.Application.UnitTests/Features/Transactions/GetTransactionHistoryQueryHandlerTests.cs
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Transactions.Queries.GetTransactionHistory;
using BankInfinity.Application.UnitTests.Features.Cards;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Application.UnitTests.Features.Transactions;

public class GetTransactionHistoryQueryHandlerTests
{
    private readonly IAccountRepository _accountRepository = Substitute.For<IAccountRepository>();
    private readonly ITransactionRepository _transactionRepository = Substitute.For<ITransactionRepository>();
    private readonly ICardRepository _cardRepository = Substitute.For<ICardRepository>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

    private GetTransactionHistoryQueryHandler CreateHandler() =>
        new(_accountRepository, _transactionRepository, _cardRepository, _currentUser);

    [Fact]
    public async Task Handle_OwnedAccount_ReturnsPageWithNextCursorWhenHasMore()
    {
        var ownerId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var account = Account.Open(ownerId, AccountType.Checking, Currency.Usd);
        var transaction = account.Credit(Money.Create(10m, Currency.Usd), "x", null, TransactionType.Deposit);

        _currentUser.UserId.Returns(ownerId);
        _accountRepository.IsOwnedByAsync(accountId, ownerId, Arg.Any<CancellationToken>()).Returns(true);
        _transactionRepository
            .GetHistoryPageAsync(accountId, Arg.Any<CursorPosition?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns((new List<Transaction> { transaction }, true));

        var query = new GetTransactionHistoryQuery(accountId, new CursorRequest());
        var result = await CreateHandler().Handle(query, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value!.HasMore.Should().BeTrue();
        result.Value.NextCursor.Should().NotBeNullOrEmpty();
        result.Value.Items.Should().ContainSingle().Which.CardLast4.Should().BeNull();
        await _cardRepository.DidNotReceive().GetLast4ByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CardPurchases_CarryTheCardsLastFourDigits()
    {
        var holder = CardTestData.Holder();
        var account = Account.Open(holder.Id, AccountType.Checking, Currency.Pln);
        account.Credit(Money.Create(100m, Currency.Pln), "seed", null, TransactionType.Deposit);
        var card = CardTestData.IssueCard(holder, account);
        var purchase = account.DebitByCard(card, Money.Create(5m, Currency.Pln), "Bakery", CardTestData.Now);
        var withdrawal = account.Debit(Money.Create(1m, Currency.Pln), "atm", null, TransactionType.Withdrawal);

        _currentUser.UserId.Returns(holder.Id);
        _accountRepository.IsOwnedByAsync(account.Id, holder.Id, Arg.Any<CancellationToken>()).Returns(true);
        _transactionRepository
            .GetHistoryPageAsync(account.Id, Arg.Any<CursorPosition?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns((new List<Transaction> { withdrawal, purchase }, false));
        _cardRepository
            .GetLast4ByIdsAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == card.Id), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, string> { [card.Id] = card.Last4 });

        var result = await CreateHandler().Handle(
            new GetTransactionHistoryQuery(account.Id, new CursorRequest()),
            TestContext.Current.CancellationToken);

        result.Value!.Items.Single(t => t.Id == purchase.Id).CardLast4.Should().Be(card.Last4);
        result.Value.Items.Single(t => t.Id == purchase.Id).Description.Should().Be("Bakery");
        result.Value.Items.Single(t => t.Id == withdrawal.Id).CardLast4.Should().BeNull();
    }

    [Fact]
    public async Task Handle_LastPage_ReturnsNullNextCursor()
    {
        var ownerId = Guid.NewGuid();
        var accountId = Guid.NewGuid();

        _currentUser.UserId.Returns(ownerId);
        _accountRepository.IsOwnedByAsync(accountId, ownerId, Arg.Any<CancellationToken>()).Returns(true);
        _transactionRepository
            .GetHistoryPageAsync(accountId, Arg.Any<CursorPosition?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns((new List<Transaction>(), false));

        var query = new GetTransactionHistoryQuery(accountId, new CursorRequest());
        var result = await CreateHandler().Handle(query, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value!.HasMore.Should().BeFalse();
        result.Value.NextCursor.Should().BeNull();
    }

    [Fact]
    public async Task Handle_NonOwnerNonAdmin_ReturnsForbidden()
    {
        var accountId = Guid.NewGuid();

        _currentUser.UserId.Returns(Guid.NewGuid());
        _currentUser.IsInRole(UserRole.Admin).Returns(false);
        _accountRepository.IsOwnedByAsync(accountId, Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(false);

        var query = new GetTransactionHistoryQuery(accountId, new CursorRequest());
        var result = await CreateHandler().Handle(query, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Forbidden);
    }
}
