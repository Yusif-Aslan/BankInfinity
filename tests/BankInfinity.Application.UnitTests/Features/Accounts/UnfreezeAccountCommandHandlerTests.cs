// tests/BankInfinity.Application.UnitTests/Features/Accounts/UnfreezeAccountCommandHandlerTests.cs
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Accounts.Commands.UnfreezeAccount;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.UnitTests.Features.Accounts;

public class UnfreezeAccountCommandHandlerTests
{
    private readonly IAccountRepository _accountRepository = Substitute.For<IAccountRepository>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

    private UnfreezeAccountCommandHandler CreateHandler() => new(_accountRepository, _currentUser);

    [Fact]
    public async Task Handle_OwnerUnfreezesOwnFrozenAccount_Succeeds()
    {
        var ownerId = Guid.NewGuid();
        var account = Account.Open(ownerId, AccountType.Checking, Currency.Usd);
        account.Freeze();

        _currentUser.UserId.Returns(ownerId);
        _accountRepository.GetByIdAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);

        var result = await CreateHandler().Handle(new UnfreezeAccountCommand(account.Id), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        account.Status.Should().Be(AccountStatus.Active);
        _accountRepository.Received(1).Update(account);
    }

    [Fact]
    public async Task Handle_NonOwnerNonAdmin_ReturnsForbiddenAndLeavesAccountFrozen()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);
        account.Freeze();

        _currentUser.UserId.Returns(Guid.NewGuid());
        _currentUser.IsInRole(UserRole.Admin).Returns(false);
        _accountRepository.GetByIdAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);

        var result = await CreateHandler().Handle(new UnfreezeAccountCommand(account.Id), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.Account.NotOwned);
        account.Status.Should().Be(AccountStatus.Frozen);
    }

    [Fact]
    public async Task Handle_AccountNotFound_ReturnsNotFound()
    {
        _currentUser.UserId.Returns(Guid.NewGuid());
        _accountRepository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Account?)null);

        var result = await CreateHandler().Handle(new UnfreezeAccountCommand(Guid.NewGuid()), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task Handle_ActiveAccount_ReturnsDomainMappedConflict()
    {
        var ownerId = Guid.NewGuid();
        var account = Account.Open(ownerId, AccountType.Checking, Currency.Usd);

        _currentUser.UserId.Returns(ownerId);
        _accountRepository.GetByIdAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);

        var result = await CreateHandler().Handle(new UnfreezeAccountCommand(account.Id), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Conflict);
    }
}
