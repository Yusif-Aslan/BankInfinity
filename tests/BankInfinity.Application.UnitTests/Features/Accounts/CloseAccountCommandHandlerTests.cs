// tests/BankInfinity.Application.UnitTests/Features/Accounts/CloseAccountCommandHandlerTests.cs
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Accounts.Commands.CloseAccount;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Application.UnitTests.Features.Accounts;

public class CloseAccountCommandHandlerTests
{
    private readonly IAccountRepository _accountRepository = Substitute.For<IAccountRepository>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

    private CloseAccountCommandHandler CreateHandler() => new(_accountRepository, _currentUser);

    [Fact]
    public async Task Handle_OwnerClosesZeroBalanceAccount_Succeeds()
    {
        var ownerId = Guid.NewGuid();
        var account = Account.Open(ownerId, AccountType.Checking, Currency.Usd);

        _currentUser.UserId.Returns(ownerId);
        _accountRepository.GetByIdAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);

        var result = await CreateHandler().Handle(new CloseAccountCommand(account.Id), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        account.Status.Should().Be(AccountStatus.Closed);
    }

    [Fact]
    public async Task Handle_NonZeroBalance_ReturnsDomainMappedValidationError()
    {
        var ownerId = Guid.NewGuid();
        var account = Account.Open(ownerId, AccountType.Checking, Currency.Usd);
        account.Credit(Money.Create(10m, Currency.Usd), "seed", null, TransactionType.Deposit);

        _currentUser.UserId.Returns(ownerId);
        _accountRepository.GetByIdAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);

        var result = await CreateHandler().Handle(new CloseAccountCommand(account.Id), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_NonOwnerNonAdmin_ReturnsForbidden()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);

        _currentUser.UserId.Returns(Guid.NewGuid());
        _currentUser.IsInRole(UserRole.Admin).Returns(false);
        _accountRepository.GetByIdAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);

        var result = await CreateHandler().Handle(new CloseAccountCommand(account.Id), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Forbidden);
    }
}
