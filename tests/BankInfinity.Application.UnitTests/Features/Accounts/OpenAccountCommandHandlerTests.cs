// tests/BankInfinity.Application.UnitTests/Features/Accounts/OpenAccountCommandHandlerTests.cs
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Accounts.Commands.OpenAccount;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.UnitTests.Features.Accounts;

public class OpenAccountCommandHandlerTests
{
    private readonly IAccountRepository _accountRepository = Substitute.For<IAccountRepository>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

    private OpenAccountCommandHandler CreateHandler() => new(_accountRepository, _currentUser);

    [Fact]
    public async Task Handle_AuthenticatedUser_OpensCheckingAccountWithFiveHundredOverdraft()
    {
        var userId = Guid.NewGuid();
        _currentUser.UserId.Returns(userId);

        var result = await CreateHandler().Handle(
            new OpenAccountCommand(AccountType.Checking, Currency.Usd), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value!.OverdraftLimit.Should().Be(500m);
        await _accountRepository.Received(1).AddAsync(Arg.Any<Account>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Unauthenticated_ReturnsUnauthorized()
    {
        _currentUser.UserId.Returns((Guid?)null);

        var result = await CreateHandler().Handle(
            new OpenAccountCommand(AccountType.Checking, Currency.Usd), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Unauthorized);
    }

    [Fact]
    public async Task Handle_SavingsAccount_HasZeroOverdraftLimit()
    {
        _currentUser.UserId.Returns(Guid.NewGuid());

        var result = await CreateHandler().Handle(
            new OpenAccountCommand(AccountType.Savings, Currency.Usd), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value!.OverdraftLimit.Should().Be(0m);
    }
}
