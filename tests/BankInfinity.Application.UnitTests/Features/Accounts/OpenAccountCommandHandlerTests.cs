// tests/BankInfinity.Application.UnitTests/Features/Accounts/OpenAccountCommandHandlerTests.cs
using BankInfinity.Application.Common.Constants;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Accounts.Commands.OpenAccount;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Application.UnitTests.Features.Accounts;

public class OpenAccountCommandHandlerTests
{
    private readonly IAccountRepository _accountRepository = Substitute.For<IAccountRepository>();
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

    private OpenAccountCommandHandler CreateHandler() => new(_accountRepository, _userRepository, _currentUser);

    private User ArrangeCurrentUser(Action<User>? transition = null)
    {
        var user = User.Register("Account Holder", EmailAddress.Create($"holder-{Guid.NewGuid():N}@example.com"), "hash", TermsOfService.CurrentVersion, DateTime.UtcNow);
        user.VerifyEmail();
        user.ApproveKyc();
        transition?.Invoke(user);

        _currentUser.UserId.Returns(user.Id);
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        return user;
    }

    [Fact]
    public async Task Handle_AuthenticatedUser_OpensCheckingAccountWithFiveHundredOverdraft()
    {
        ArrangeCurrentUser();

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
        ArrangeCurrentUser();

        var result = await CreateHandler().Handle(
            new OpenAccountCommand(AccountType.Savings, Currency.Usd), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value!.OverdraftLimit.Should().Be(0m);
    }

    [Fact]
    public async Task Handle_UserAlreadyHoldsOpenAccountOfSameTypeAndCurrency_ReturnsAlreadyExistsConflict()
    {
        var user = ArrangeCurrentUser();
        _accountRepository
            .ExistsOpenAsync(user.Id, AccountType.Checking, Currency.Eur, Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await CreateHandler().Handle(
            new OpenAccountCommand(AccountType.Checking, Currency.Eur), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be(ErrorCodes.Account.AlreadyExists);
        await _accountRepository.DidNotReceive().AddAsync(Arg.Any<Account>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_OnlyClosedAccountOfSameTypeAndCurrency_OpensNewAccount()
    {
        // ExistsOpenAsync ignores closed accounts, so a closed one reports no open match.
        var user = ArrangeCurrentUser();
        _accountRepository
            .ExistsOpenAsync(user.Id, AccountType.Savings, Currency.Pln, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await CreateHandler().Handle(
            new OpenAccountCommand(AccountType.Savings, Currency.Pln), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Currency.Should().Be(Currency.Pln);
        await _accountRepository.Received(1).AddAsync(Arg.Any<Account>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SuspendedUser_ReturnsForbiddenInvalidState()
    {
        ArrangeCurrentUser(user => user.Suspend());

        var result = await CreateHandler().Handle(
            new OpenAccountCommand(AccountType.Checking, Currency.Usd), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.User.InvalidState);
        await _accountRepository.DidNotReceive().AddAsync(Arg.Any<Account>(), Arg.Any<CancellationToken>());
    }
}
