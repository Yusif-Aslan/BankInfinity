// tests/BankInfinity.Domain.UnitTests/Entities/AccountTests.cs
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.Events;
using BankInfinity.Domain.Exceptions;
using BankInfinity.Domain.ValueObjects;
using FluentAssertions;

namespace BankInfinity.Domain.UnitTests.Entities;

public class AccountTests
{
    [Fact]
    public void Open_Checking_HasFiveHundredOverdraftLimitAndIsActive()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);

        account.OverdraftLimit.Should().Be(500m);
        account.Status.Should().Be(AccountStatus.Active);
        account.Balance.Amount.Should().Be(0m);
    }

    [Fact]
    public void Open_Savings_HasZeroOverdraftLimit()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Savings, Currency.Usd, interestRate: 0.05m);

        account.OverdraftLimit.Should().Be(0m);
    }

    [Fact]
    public void Debit_WithinOverdraftFloor_Succeeds()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);

        var transaction = account.Debit(Money.Create(500m, Currency.Usd), "atm withdrawal", null, TransactionType.Withdrawal);

        account.Balance.Amount.Should().Be(-500m);
        transaction.BalanceAfter.Amount.Should().Be(-500m);
    }

    [Fact]
    public void Debit_BeyondOverdraftFloor_ThrowsInsufficientFundsException()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);

        var act = () => account.Debit(Money.Create(500.01m, Currency.Usd), "atm withdrawal", null, TransactionType.Withdrawal);

        act.Should().Throw<InsufficientFundsException>();
    }

    [Fact]
    public void Debit_OnSavingsAccount_CannotGoNegative()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Savings, Currency.Usd);
        account.Credit(Money.Create(100m, Currency.Usd), "seed", null, TransactionType.Deposit);

        var act = () => account.Debit(Money.Create(100.01m, Currency.Usd), "withdrawal", null, TransactionType.Withdrawal);

        act.Should().Throw<InsufficientFundsException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Debit_NonPositiveAmount_ThrowsNonPositiveAmountException(decimal amount)
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);

        var act = () => account.Debit(Money.Create(amount, Currency.Usd), "x", null, TransactionType.Withdrawal);

        act.Should().Throw<NonPositiveAmountException>();
    }

    [Fact]
    public void Debit_OnFrozenAccount_ThrowsAccountNotActiveException()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);
        account.Freeze();

        var act = () => account.Debit(Money.Create(10m, Currency.Usd), "x", null, TransactionType.Withdrawal);

        act.Should().Throw<AccountNotActiveException>();
    }

    [Fact]
    public void Credit_IncreasesBalanceAndReturnsLedgerEntry()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);

        var transaction = account.Credit(Money.Create(250m, Currency.Usd), "deposit", null, TransactionType.Deposit);

        account.Balance.Amount.Should().Be(250m);
        transaction.Amount.Amount.Should().Be(250m);
        transaction.BalanceAfter.Amount.Should().Be(250m);
        transaction.Category.Should().Be(ExpenseCategory.Uncategorized);
    }

    [Fact]
    public void ApplyInterest_OnCheckingAccount_ThrowsInterestNotApplicableException()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);

        var act = () => account.ApplyInterest(DateTime.UtcNow);

        act.Should().Throw<InterestNotApplicableException>();
    }

    [Fact]
    public void ApplyInterest_TwiceOnSameCalendarDay_ThrowsInterestNotApplicableException()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Savings, Currency.Usd, interestRate: 0.05m);
        account.Credit(Money.Create(1000m, Currency.Usd), "seed", null, TransactionType.Deposit);
        // Fixed midday anchor — DateTime.UtcNow.AddHours(2) would flakily cross into the next
        // calendar day whenever the test happens to run within 2 hours of UTC midnight.
        var now = new DateTime(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);

        account.ApplyInterest(now);
        var act = () => account.ApplyInterest(now.AddHours(2));

        act.Should().Throw<InterestNotApplicableException>();
    }

    [Fact]
    public void ApplyInterest_OnDifferentCalendarDays_SucceedsBothTimes()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Savings, Currency.Usd, interestRate: 0.05m);
        account.Credit(Money.Create(1000m, Currency.Usd), "seed", null, TransactionType.Deposit);
        var day1 = DateTime.UtcNow;

        account.ApplyInterest(day1);
        var act = () => account.ApplyInterest(day1.AddDays(1));

        act.Should().NotThrow();
    }

    [Fact]
    public void ApplyInterest_WithPositiveAccrual_RaisesInterestAppliedDomainEventAndReturnsTransaction()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Savings, Currency.Usd, interestRate: 0.365m);
        account.Credit(Money.Create(1000m, Currency.Usd), "seed", null, TransactionType.Deposit);

        var transaction = account.ApplyInterest(DateTime.UtcNow);

        transaction.Should().NotBeNull();
        transaction!.Type.Should().Be(TransactionType.InterestAccrual);
        account.DomainEvents.Should().ContainSingle(e => e is InterestAppliedDomainEvent);
    }

    [Fact]
    public void ApplyInterest_WithZeroBalance_ReturnsNullAndRaisesNoEvent()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Savings, Currency.Usd, interestRate: 0.05m);

        var transaction = account.ApplyInterest(DateTime.UtcNow);

        transaction.Should().BeNull();
        account.DomainEvents.Should().BeEmpty();
        account.LastInterestAccrualUtc.Should().NotBeNull();
    }

    [Fact]
    public void Freeze_FromActive_Succeeds()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);

        account.Freeze();

        account.Status.Should().Be(AccountStatus.Frozen);
    }

    [Fact]
    public void Freeze_FromFrozen_ThrowsInvalidAccountStateTransitionException()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);
        account.Freeze();

        var act = () => account.Freeze();

        act.Should().Throw<InvalidAccountStateTransitionException>();
    }

    [Fact]
    public void Unfreeze_FromFrozen_BecomesActive()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);
        account.Freeze();

        account.Unfreeze();

        account.Status.Should().Be(AccountStatus.Active);
    }

    [Fact]
    public void Unfreeze_FromActive_ThrowsInvalidAccountStateTransitionException()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);

        var act = () => account.Unfreeze();

        act.Should().Throw<InvalidAccountStateTransitionException>();
    }

    [Fact]
    public void Unfreeze_FromClosed_ThrowsInvalidAccountStateTransitionException()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);
        account.Close();

        var act = () => account.Unfreeze();

        act.Should().Throw<InvalidAccountStateTransitionException>();
        account.Status.Should().Be(AccountStatus.Closed);
    }

    [Fact]
    public void Close_WithZeroBalance_Succeeds()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);

        account.Close();

        account.Status.Should().Be(AccountStatus.Closed);
    }

    [Fact]
    public void Close_WithNonZeroBalance_ThrowsDomainValidationException()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);
        account.Credit(Money.Create(10m, Currency.Usd), "deposit", null, TransactionType.Deposit);

        var act = () => account.Close();

        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Close_AlreadyClosed_ThrowsInvalidAccountStateTransitionException()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);
        account.Close();

        var act = () => account.Close();

        act.Should().Throw<InvalidAccountStateTransitionException>();
    }
}
