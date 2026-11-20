// tests/BankInfinity.Application.UnitTests/Features/Transactions/GetTransactionHistoryQueryHandlerTests.cs
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Transactions.Queries.GetTransactionHistory;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Application.UnitTests.Features.Transactions;

public class GetTransactionHistoryQueryHandlerTests
{
    private readonly IAccountRepository _accountRepository = Substitute.For<IAccountRepository>();
    private readonly ITransactionRepository _transactionRepository = Substitute.For<ITransactionRepository>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

    private GetTransactionHistoryQueryHandler CreateHandler() =>
        new(_accountRepository, _transactionRepository, _currentUser);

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
        result.Value.Items.Should().ContainSingle();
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
