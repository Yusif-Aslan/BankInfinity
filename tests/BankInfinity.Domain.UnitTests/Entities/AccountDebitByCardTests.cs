// tests/BankInfinity.Domain.UnitTests/Entities/AccountDebitByCardTests.cs
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.Exceptions;
using BankInfinity.Domain.ValueObjects;
using FluentAssertions;

namespace BankInfinity.Domain.UnitTests.Entities;

public class AccountDebitByCardTests
{
    private static readonly DateTime IssuedAt = new(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime PaidAt = IssuedAt.AddDays(1);

    private readonly User _holder = User.Register(
        "Card Holder",
        EmailAddress.Create("holder@example.com"),
        "password-hash",
        "2026-01",
        IssuedAt);

    [Fact]
    public void DebitByCard_WithUsableCard_DebitsAndLinksTheCard()
    {
        var (account, card) = OpenAccountWithCard();

        var transaction = account.DebitByCard(card, Money.Create(12.50m, Currency.Pln), "Coffee Corner", PaidAt);

        account.Balance.Amount.Should().Be(87.50m);
        transaction.CardId.Should().Be(card.Id);
        transaction.AccountId.Should().Be(account.Id);
        transaction.Type.Should().Be(TransactionType.CardPurchase);
        transaction.Description.Should().Be("Coffee Corner");
        transaction.TransferGroupId.Should().BeNull();
    }

    [Fact]
    public void DebitByCard_WithFrozenCard_ThrowsAndLeavesBalance()
    {
        var (account, card) = OpenAccountWithCard();
        card.Freeze();

        var act = () => account.DebitByCard(card, Money.Create(1m, Currency.Pln), "Shop", PaidAt);

        act.Should().Throw<CardNotUsableException>().Which.Status.Should().Be(CardStatus.Frozen);
        account.Balance.Amount.Should().Be(100m);
    }

    [Fact]
    public void DebitByCard_WithTerminatedCard_Throws()
    {
        var (account, card) = OpenAccountWithCard();
        card.Terminate(PaidAt);

        var act = () => account.DebitByCard(card, Money.Create(1m, Currency.Pln), "Shop", PaidAt);

        act.Should().Throw<CardNotUsableException>();
    }

    [Fact]
    public void DebitByCard_WithExpiredCard_Throws()
    {
        var (account, card) = OpenAccountWithCard();
        var afterExpiry = new DateTime(card.ExpiryYear, card.ExpiryMonth, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1);

        var act = () => account.DebitByCard(card, Money.Create(1m, Currency.Pln), "Shop", afterExpiry);

        act.Should().Throw<CardNotUsableException>();
    }

    [Fact]
    public void DebitByCard_WithCardOfAnotherAccount_Throws()
    {
        var (account, _) = OpenAccountWithCard();
        var (_, otherCard) = OpenAccountWithCard();

        var act = () => account.DebitByCard(otherCard, Money.Create(1m, Currency.Pln), "Shop", PaidAt);

        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void DebitByCard_OnFrozenAccount_ThrowsAccountNotActive()
    {
        var (account, card) = OpenAccountWithCard();
        account.Freeze();

        var act = () => account.DebitByCard(card, Money.Create(1m, Currency.Pln), "Shop", PaidAt);

        act.Should().Throw<AccountNotActiveException>();
    }

    [Fact]
    public void Debit_WithoutCard_LeavesCardIdEmpty()
    {
        var (account, _) = OpenAccountWithCard();

        var transaction = account.Debit(Money.Create(1m, Currency.Pln), "withdrawal", null, TransactionType.Withdrawal);

        transaction.CardId.Should().BeNull();
    }

    private (Account Account, Card Card) OpenAccountWithCard()
    {
        var account = Account.Open(_holder.Id, AccountType.Checking, Currency.Pln);
        account.Credit(Money.Create(100m, Currency.Pln), "seed", null, TransactionType.Deposit);

        var card = Card.Issue(account, _holder, new ProtectedPan("4242", [1, 2, 3], [4, 5, 6], "k1"), 0, IssuedAt);

        return (account, card);
    }
}
