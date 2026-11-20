// tests/BankInfinity.Domain.UnitTests/ValueObjects/MoneyTests.cs
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.Exceptions;
using BankInfinity.Domain.ValueObjects;
using FluentAssertions;

namespace BankInfinity.Domain.UnitTests.ValueObjects;

public class MoneyTests
{
    [Theory]
    [InlineData(2.345, 2.34)] // midpoint, rounds to even (4)
    [InlineData(2.355, 2.36)] // midpoint, rounds to even (6)
    [InlineData(10.004, 10.00)]
    [InlineData(10.006, 10.01)]
    public void Create_RoundsToTwoDecimalPlacesUsingBankersRounding(decimal input, decimal expected)
    {
        var money = Money.Create(input, Currency.Usd);

        money.Amount.Should().Be(expected);
    }

    [Fact]
    public void Zero_CreatesZeroAmountInGivenCurrency()
    {
        var money = Money.Zero(Currency.Eur);

        money.Amount.Should().Be(0m);
        money.Currency.Should().Be(Currency.Eur);
    }

    [Fact]
    public void Addition_WithSameCurrency_SumsAmounts()
    {
        var left = Money.Create(10.50m, Currency.Usd);
        var right = Money.Create(5.25m, Currency.Usd);

        var result = left + right;

        result.Amount.Should().Be(15.75m);
        result.Currency.Should().Be(Currency.Usd);
    }

    [Fact]
    public void Subtraction_WithSameCurrency_SubtractsAmounts()
    {
        var left = Money.Create(10.50m, Currency.Usd);
        var right = Money.Create(5.25m, Currency.Usd);

        var result = left - right;

        result.Amount.Should().Be(5.25m);
    }

    [Fact]
    public void Addition_WithDifferentCurrencies_ThrowsCurrencyMismatchException()
    {
        var usd = Money.Create(10m, Currency.Usd);
        var eur = Money.Create(10m, Currency.Eur);

        var act = () => usd + eur;

        act.Should().Throw<CurrencyMismatchException>();
    }

    [Fact]
    public void ComparisonOperators_WithDifferentCurrencies_ThrowCurrencyMismatchException()
    {
        var usd = Money.Create(10m, Currency.Usd);
        var eur = Money.Create(5m, Currency.Eur);

        var act = () => usd > eur;

        act.Should().Throw<CurrencyMismatchException>();
    }

    [Fact]
    public void ComparisonOperators_WithSameCurrency_CompareAmounts()
    {
        var larger = Money.Create(10m, Currency.Usd);
        var smaller = Money.Create(5m, Currency.Usd);

        (larger > smaller).Should().BeTrue();
        (smaller < larger).Should().BeTrue();
        (larger >= smaller).Should().BeTrue();
        (smaller <= larger).Should().BeTrue();
    }
}
