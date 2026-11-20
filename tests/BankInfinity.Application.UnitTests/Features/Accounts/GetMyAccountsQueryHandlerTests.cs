// tests/BankInfinity.Application.UnitTests/Features/Accounts/GetMyAccountsQueryHandlerTests.cs
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Accounts.Queries.GetMyAccounts;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.UnitTests.Features.Accounts;

public class GetMyAccountsQueryHandlerTests
{
    private readonly IAccountRepository _accountRepository = Substitute.For<IAccountRepository>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

    private GetMyAccountsQueryHandler CreateHandler() => new(_accountRepository, _currentUser);

    [Fact]
    public async Task Handle_AuthenticatedUser_ReturnsOnlyTheirAccounts()
    {
        var userId = Guid.NewGuid();
        var account = Account.Open(userId, AccountType.Checking, Currency.Usd);

        _currentUser.UserId.Returns(userId);
        _accountRepository.GetByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns([account]);

        var result = await CreateHandler().Handle(new GetMyAccountsQuery(), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle(a => a.Id == account.Id);
    }

    [Fact]
    public async Task Handle_Unauthenticated_ReturnsUnauthorized()
    {
        _currentUser.UserId.Returns((Guid?)null);

        var result = await CreateHandler().Handle(new GetMyAccountsQuery(), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Unauthorized);
    }
}
