// tests/BankInfinity.Application.UnitTests/Features/Accounts/LookupAccountQueryHandlerTests.cs
using BankInfinity.Application.Common.Constants;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Accounts.Queries.LookupAccount;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Application.UnitTests.Features.Accounts;

public class LookupAccountQueryHandlerTests
{
    private readonly IAccountRepository _accountRepository = Substitute.For<IAccountRepository>();
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();

    private LookupAccountQueryHandler CreateHandler() => new(_accountRepository, _userRepository);

    private (Account Account, User Holder) ArrangeAccount()
    {
        var holder = User.Register("Yusif-Aslan Mammadov", EmailAddress.Create("holder@example.com"), "hash", TermsOfService.CurrentVersion, DateTime.UtcNow);
        var account = Account.Open(holder.Id, AccountType.Checking, Currency.Eur);
        _accountRepository.GetByAccountNumberAsync(account.AccountNumber.Value, Arg.Any<CancellationToken>()).Returns(account);
        _userRepository.GetByIdAsync(holder.Id, Arg.Any<CancellationToken>()).Returns(holder);
        return (account, holder);
    }

    [Fact]
    public async Task Handle_ActiveAccount_ReturnsIdCurrencyAndMaskedName()
    {
        var (account, _) = ArrangeAccount();

        var result = await CreateHandler().Handle(new LookupAccountQuery(account.AccountNumber.Value), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value!.AccountId.Should().Be(account.Id);
        result.Value.Currency.Should().Be(Currency.Eur);
        result.Value.HolderName.Should().Be("Yusif-Aslan M.");
    }

    [Fact]
    public async Task Handle_AcceptsPastedFormatting()
    {
        var (account, _) = ArrangeAccount();
        var number = account.AccountNumber.Value;
        var messy = $" {number[..2].ToLowerInvariant()} {number[2..6]}-{number[6..]} ";

        var result = await CreateHandler().Handle(new LookupAccountQuery(messy), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_FrozenAccount_LooksLikeNotFound()
    {
        var (account, _) = ArrangeAccount();
        account.Freeze();

        var result = await CreateHandler().Handle(new LookupAccountQuery(account.AccountNumber.Value), TestContext.Current.CancellationToken);

        result.Error!.Code.Should().Be(ErrorCodes.Account.NotFound);
    }

    [Theory]
    [InlineData("")]
    [InlineData("BI123")]
    [InlineData("BI000000001")] // well-formed but bad Luhn check digit
    public async Task Handle_InvalidNumber_ReturnsNotFoundWithoutQuerying(string input)
    {
        var result = await CreateHandler().Handle(new LookupAccountQuery(input), TestContext.Current.CancellationToken);

        result.Error!.Code.Should().Be(ErrorCodes.Account.NotFound);
        await _accountRepository.DidNotReceiveWithAnyArgs().GetByAccountNumberAsync(default!, TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("Yusif-Aslan Mammadov", "Yusif-Aslan M.")]
    [InlineData("Ada  Byron  lovelace", "Ada L.")]
    [InlineData("Cher", "Cher")]
    public void MaskHolderName_KeepsFirstNameAndLastInitial(string fullName, string expected) =>
        LookupAccountQueryHandler.MaskHolderName(fullName).Should().Be(expected);
}
