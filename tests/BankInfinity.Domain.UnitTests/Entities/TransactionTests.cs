// tests/BankInfinity.Domain.UnitTests/Entities/TransactionTests.cs
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;
using FluentAssertions;

namespace BankInfinity.Domain.UnitTests.Entities;

public class TransactionTests
{
    [Fact]
    public void CreatedViaAccountDebit_StartsUncategorized()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);

        var transaction = account.Debit(Money.Create(50m, Currency.Usd), "coffee", null, TransactionType.CardPurchase);

        transaction.Category.Should().Be(ExpenseCategory.Uncategorized);
    }

    [Fact]
    public void ApplyCategory_SetsCategory()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);
        var transaction = account.Debit(Money.Create(50m, Currency.Usd), "coffee", null, TransactionType.CardPurchase);

        transaction.ApplyCategory(ExpenseCategory.Dining);

        transaction.Category.Should().Be(ExpenseCategory.Dining);
    }
}
