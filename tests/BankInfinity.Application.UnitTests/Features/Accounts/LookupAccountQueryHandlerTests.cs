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
        _accountRepository.GetByIbanAsync(account.Iban.Value, Arg.Any<CancellationToken>()).Returns(account);
        _userRepository.GetByIdAsync(holder.Id, Arg.Any<CancellationToken>()).Returns(holder);
        return (account, holder);
    }

    [Fact]
    public async Task Handle_ActiveAccount_ReturnsIdIbanCurrencyAndMaskedName()
    {
        var (account, _) = ArrangeAccount();

        var result = await CreateHandler().Handle(new LookupAccountQuery(account.Iban.Value), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value!.AccountId.Should().Be(account.Id);
        result.Value.Iban.Should().Be(account.Iban.Value);
        result.Value.Currency.Should().Be(Currency.Eur);
        result.Value.HolderName.Should().Be("Yusif-Aslan M.");
    }

    [Fact]
    public async Task Handle_PastedDisplayFormatInLowerCase_FindsAccount()
    {
        var (account, _) = ArrangeAccount();
        var pasted = $" {account.Iban.ToDisplayString().ToLowerInvariant()} ";

        var result = await CreateHandler().Handle(new LookupAccountQuery(pasted), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value!.AccountId.Should().Be(account.Id);
    }

    [Fact]
    public async Task Handle_DomesticNrbWithoutCountryCode_FindsAccount()
    {
        var (account, _) = ArrangeAccount();

        var result = await CreateHandler().Handle(new LookupAccountQuery(account.Iban.Value[2..]), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value!.AccountId.Should().Be(account.Id);
    }

    [Fact]
    public async Task Handle_FrozenAccount_LooksLikeNotFound()
    {
        var (account, _) = ArrangeAccount();
        account.Freeze();

        var result = await CreateHandler().Handle(new LookupAccountQuery(account.Iban.Value), TestContext.Current.CancellationToken);

        result.Error!.Code.Should().Be(ErrorCodes.Account.NotFound);
    }

    [Theory]
    [InlineData("")]
    [InlineData("PL61")]
    [InlineData("PL62109010140000071219812874")] // well-formed but bad mod 97 check digits
    [InlineData("PL61109010140000071219812874")] // valid IBAN of another bank: only internal transfers exist
    public async Task Handle_InvalidOrForeignIban_ReturnsNotFoundWithoutQuerying(string input)
    {
        var result = await CreateHandler().Handle(new LookupAccountQuery(input), TestContext.Current.CancellationToken);

        result.Error!.Code.Should().Be(ErrorCodes.Account.NotFound);
        await _accountRepository.DidNotReceiveWithAnyArgs().GetByIbanAsync(default!, TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("Yusif-Aslan Mammadov", "Yusif-Aslan M.")]
    [InlineData("Ada  Byron  lovelace", "Ada L.")]
    [InlineData("Cher", "Cher")]
    public void MaskHolderName_KeepsFirstNameAndLastInitial(string fullName, string expected) =>
        LookupAccountQueryHandler.MaskHolderName(fullName).Should().Be(expected);
}
