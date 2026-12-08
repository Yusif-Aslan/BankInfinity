// tests/BankInfinity.Domain.UnitTests/Entities/CardTests.cs
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.Exceptions;
using BankInfinity.Domain.ValueObjects;
using FluentAssertions;

namespace BankInfinity.Domain.UnitTests.Entities;

public class CardTests
{
    private static readonly DateTime IssuedAt = new(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);

    private readonly User _holder = User.Register(
        "Zoë Łukasiewicz-Østergaard",
        EmailAddress.Create("zoe@example.com"),
        "password-hash",
        "2026-01",
        IssuedAt);

    private static ProtectedPan Pan() => new("4242", [1, 2, 3], [4, 5, 6], "k1");

    [Fact]
    public void Issue_OnActiveAccount_CreatesActiveVirtualCardForAccountOwner()
    {
        var account = Account.Open(_holder.Id, AccountType.Checking, Currency.Pln);

        var card = Card.Issue(account, _holder, Pan(), 0, IssuedAt);

        card.AccountId.Should().Be(account.Id);
        card.UserId.Should().Be(_holder.Id);
        card.Status.Should().Be(CardStatus.Active);
        card.Kind.Should().Be(CardKind.Virtual);
        card.Last4.Should().Be("4242");
        card.PanKeyId.Should().Be("k1");
        card.CardholderName.Should().Be("ZOE LUKASIEWICZ-OSTERGAARD");
        card.TerminatedAtUtc.Should().BeNull();
    }

    [Theory]
    [InlineData(2026, 12, 12, 2029)]
    [InlineData(2026, 1, 1, 2029)]
    [InlineData(2027, 2, 2, 2030)]
    public void Issue_ExpiresThirtySixMonthsAfterIssueMonth(int year, int month, int expectedMonth, int expectedYear)
    {
        var account = Account.Open(_holder.Id, AccountType.Checking, Currency.Pln);

        var card = Card.Issue(account, _holder, Pan(), 0, new DateTime(year, month, 28, 23, 59, 0, DateTimeKind.Utc));

        card.ExpiryMonth.Should().Be(expectedMonth);
        card.ExpiryYear.Should().Be(expectedYear);
    }

    [Fact]
    public void IsExpired_ValidThroughLastDayOfExpiryMonth()
    {
        var card = IssueCard();

        card.IsExpired(new DateTime(2029, 12, 31, 23, 59, 59, DateTimeKind.Utc)).Should().BeFalse();
        card.IsExpired(new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc)).Should().BeTrue();
    }

    [Fact]
    public void IsUsable_OnlyWhenActiveAndNotExpired()
    {
        var card = IssueCard();
        var beforeExpiry = new DateTime(2028, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        var afterExpiry = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        card.IsUsable(beforeExpiry).Should().BeTrue();
        card.IsUsable(afterExpiry).Should().BeFalse();

        card.Freeze();
        card.IsUsable(beforeExpiry).Should().BeFalse();

        card.Unfreeze();
        card.Terminate(beforeExpiry);
        card.IsUsable(beforeExpiry).Should().BeFalse();
    }

    [Fact]
    public void CanBeRevealed_WhenActiveOrFrozen_ButNotWhenTerminatedOrExpired()
    {
        var card = IssueCard();
        var beforeExpiry = new DateTime(2028, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        var afterExpiry = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        card.CanBeRevealed(beforeExpiry).Should().BeTrue();
        card.CanBeRevealed(afterExpiry).Should().BeFalse();

        card.Freeze();
        card.CanBeRevealed(beforeExpiry).Should().BeTrue();

        card.Terminate(beforeExpiry);
        card.CanBeRevealed(beforeExpiry).Should().BeFalse();
    }

    [Theory]
    [InlineData(AccountStatus.Frozen)]
    [InlineData(AccountStatus.Closed)]
    public void Issue_OnNonActiveAccount_Throws(AccountStatus status)
    {
        var account = Account.Open(_holder.Id, AccountType.Checking, Currency.Pln);

        if (status == AccountStatus.Frozen)
            account.Freeze();
        else
            account.Close();

        var act = () => Card.Issue(account, _holder, Pan(), 0, IssuedAt);

        act.Should().Throw<AccountNotActiveException>();
    }

    [Fact]
    public void Issue_WhenAccountAlreadyHasThreeCards_Throws()
    {
        var account = Account.Open(_holder.Id, AccountType.Checking, Currency.Pln);

        var act = () => Card.Issue(account, _holder, Pan(), Card.MaxNonTerminatedCardsPerAccount, IssuedAt);

        act.Should().Throw<CardLimitReachedException>().Which.Limit.Should().Be(3);
    }

    [Fact]
    public void Issue_ToSomeoneOtherThanAccountOwner_Throws()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Pln);

        var act = () => Card.Issue(account, _holder, Pan(), 0, IssuedAt);

        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void FreezeAndUnfreeze_RoundTrip()
    {
        var card = IssueCard();

        card.Freeze();
        card.Status.Should().Be(CardStatus.Frozen);

        card.Unfreeze();
        card.Status.Should().Be(CardStatus.Active);
    }

    [Fact]
    public void Freeze_WhenAlreadyFrozen_Throws()
    {
        var card = IssueCard();
        card.Freeze();

        var act = card.Freeze;

        act.Should().Throw<InvalidCardStateTransitionException>();
    }

    [Fact]
    public void Unfreeze_WhenActive_Throws()
    {
        var card = IssueCard();

        var act = card.Unfreeze;

        act.Should().Throw<InvalidCardStateTransitionException>();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Terminate_FromActiveOrFrozen_RecordsTime(bool frozenFirst)
    {
        var card = IssueCard();
        var terminatedAt = IssuedAt.AddDays(3);

        if (frozenFirst)
            card.Freeze();

        card.Terminate(terminatedAt);

        card.Status.Should().Be(CardStatus.Terminated);
        card.TerminatedAtUtc.Should().Be(terminatedAt);
    }

    [Fact]
    public void Terminated_IsFinal()
    {
        var card = IssueCard();
        card.Terminate(IssuedAt);

        ((Action)card.Freeze).Should().Throw<InvalidCardStateTransitionException>();
        ((Action)card.Unfreeze).Should().Throw<InvalidCardStateTransitionException>();
        card.Invoking(c => c.Terminate(IssuedAt)).Should().Throw<InvalidCardStateTransitionException>();
        card.Status.Should().Be(CardStatus.Terminated);
    }

    private Card IssueCard()
    {
        var account = Account.Open(_holder.Id, AccountType.Checking, Currency.Pln);
        return Card.Issue(account, _holder, Pan(), 0, IssuedAt);
    }
}
