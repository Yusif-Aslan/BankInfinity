// tests/BankInfinity.Application.UnitTests/Categorization/RuleBasedTransactionCategorizerTests.cs
using BankInfinity.Domain.Enums;
using BankInfinity.Infrastructure.Categorization;

namespace BankInfinity.Application.UnitTests.Categorization;

public class RuleBasedTransactionCategorizerTests
{
    private readonly RuleBasedTransactionCategorizer _categorizer = new();

    [Theory]
    [InlineData("WALMART SUPERCENTER #1234", ExpenseCategory.Groceries)]
    [InlineData("Whole Foods Market", ExpenseCategory.Groceries)]
    [InlineData("STARBUCKS COFFEE #4521", ExpenseCategory.Dining)]
    [InlineData("McDonald's Restaurant", ExpenseCategory.Dining)]
    [InlineData("UBER TRIP HELP.UBER.COM", ExpenseCategory.Transport)]
    [InlineData("Shell Gas Station", ExpenseCategory.Transport)]
    [InlineData("Delta Airlines Flight", ExpenseCategory.Travel)]
    [InlineData("Marriott Hotel Downtown", ExpenseCategory.Travel)]
    [InlineData("Comcast Internet Service", ExpenseCategory.Utilities)]
    [InlineData("City Electric Company", ExpenseCategory.Utilities)]
    [InlineData("Netflix.com Subscription", ExpenseCategory.Entertainment)]
    [InlineData("Spotify Premium", ExpenseCategory.Entertainment)]
    [InlineData("CVS Pharmacy #221", ExpenseCategory.Healthcare)]
    [InlineData("City General Hospital", ExpenseCategory.Healthcare)]
    [InlineData("Coursera Online Course", ExpenseCategory.Education)]
    [InlineData("State University Tuition", ExpenseCategory.Education)]
    [InlineData("Amazon.com Purchase", ExpenseCategory.Shopping)]
    [InlineData("Best Buy Electronics", ExpenseCategory.Shopping)]
    [InlineData("Monthly Rent Payment", ExpenseCategory.Rent)]
    [InlineData("Payroll Direct Deposit", ExpenseCategory.Salary)]
    public void Categorize_MatchesExpectedCategoryForRepresentativeDescriptions(string description, ExpenseCategory expected)
    {
        var category = _categorizer.Categorize(description, 42.50m, TransactionType.CardPurchase);

        category.Should().Be(expected);
    }

    [Fact]
    public void Categorize_UnrecognizedDescription_FallsBackToOther()
    {
        var category = _categorizer.Categorize("XYZ CORP UNKNOWN VENDOR 99871", 10m, TransactionType.CardPurchase);

        category.Should().Be(ExpenseCategory.Other);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Categorize_EmptyOrUnusableDescription_ReturnsUncategorized(string? description)
    {
        var category = _categorizer.Categorize(description!, 10m, TransactionType.CardPurchase);

        category.Should().Be(ExpenseCategory.Uncategorized);
    }

    [Theory]
    [InlineData(TransactionType.TransferOut)]
    [InlineData(TransactionType.TransferIn)]
    public void Categorize_TransferTypes_AlwaysReturnTransferMovementRegardlessOfDescription(TransactionType type)
    {
        var category = _categorizer.Categorize("WALMART GROCERIES", 100m, type);

        category.Should().Be(ExpenseCategory.TransferMovement);
    }

    [Fact]
    public void Categorize_InterestAccrual_AlwaysReturnsOtherRegardlessOfDescription()
    {
        var category = _categorizer.Categorize("Netflix Subscription", 5m, TransactionType.InterestAccrual);

        category.Should().Be(ExpenseCategory.Other);
    }

    [Fact]
    public void Categorize_Fee_AlwaysReturnsFeesRegardlessOfDescription()
    {
        var category = _categorizer.Categorize("Amazon Purchase", 2m, TransactionType.Fee);

        category.Should().Be(ExpenseCategory.Fees);
    }

    [Fact]
    public void Categorize_SameInputTwice_IsDeterministic()
    {
        var first = _categorizer.Categorize("STARBUCKS #123", 5.75m, TransactionType.CardPurchase);
        var second = _categorizer.Categorize("STARBUCKS #123", 5.75m, TransactionType.CardPurchase);

        first.Should().Be(second);
    }
}
