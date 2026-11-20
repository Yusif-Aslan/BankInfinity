// src/BankInfinity.Infrastructure/Categorization/RuleBasedTransactionCategorizer.cs
using System.Text.RegularExpressions;
using BankInfinity.Application.Common.Interfaces.Categorization;
using BankInfinity.Domain.Enums;

namespace BankInfinity.Infrastructure.Categorization;

/// <summary>
/// Deterministic, priority-ordered keyword categorizer (no AI, no
/// messaging). Pure and synchronous: no I/O, no clock access, no randomness; the same input
/// always yields the same category.
/// </summary>
public sealed partial class RuleBasedTransactionCategorizer : ITransactionCategorizer
{
    public ExpenseCategory Categorize(string description, decimal amount, TransactionType type)
    {
        // Structural rules take precedence over text matching.
        switch (type)
        {
            case TransactionType.TransferOut or TransactionType.TransferIn:
                return ExpenseCategory.TransferMovement;
            case TransactionType.InterestAccrual:
                return ExpenseCategory.Other;
            case TransactionType.Fee:
                return ExpenseCategory.Fees;
        }

        if (string.IsNullOrWhiteSpace(description))
            return ExpenseCategory.Uncategorized;

        foreach (var (pattern, category) in Rules)
        {
            if (pattern().IsMatch(description))
                return category;
        }

        return ExpenseCategory.Other;
    }

    // First match by priority wins.
    private static readonly (Func<Regex> Pattern, ExpenseCategory Category)[] Rules =
    [
        (SalaryRegex, ExpenseCategory.Salary),
        (RentRegex, ExpenseCategory.Rent),
        (GroceriesRegex, ExpenseCategory.Groceries),
        (DiningRegex, ExpenseCategory.Dining),
        (TransportRegex, ExpenseCategory.Transport),
        (TravelRegex, ExpenseCategory.Travel),
        (UtilitiesRegex, ExpenseCategory.Utilities),
        (EntertainmentRegex, ExpenseCategory.Entertainment),
        (HealthcareRegex, ExpenseCategory.Healthcare),
        (EducationRegex, ExpenseCategory.Education),
        (ShoppingRegex, ExpenseCategory.Shopping)
    ];

    [GeneratedRegex(@"payroll|salary|direct\s*deposit|paycheck", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SalaryRegex();

    [GeneratedRegex(@"\brent\b|landlord|property\s*management|lease\s*payment", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RentRegex();

    [GeneratedRegex(@"walmart|kroger|safeway|whole\s*foods|trader\s*joe|grocery|groceries|supermarket|aldi|costco|publix", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex GroceriesRegex();

    [GeneratedRegex(@"restaurant|cafe|coffee|starbucks|mcdonald|pizza|diner|bistro|eatery|doordash|uber\s*eats|grubhub", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DiningRegex();

    [GeneratedRegex(@"\buber\b|\blyft\b|\btaxi\b|gas\s*station|fuel|\bshell\b|chevron|\bexxon\b|\bbp\b|parking|transit|\bmetro\b|\bsubway\b(?!\s*sandwich)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TransportRegex();

    [GeneratedRegex(@"airline|\bflight\b|\bhotel\b|marriott|hilton|airbnb|expedia|booking\.com|rental\s*car", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TravelRegex();

    [GeneratedRegex(@"electric|water\s*utility|internet\s*service|comcast|verizon|at&t|utility\s*bill|power\s*company|gas\s*company", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UtilitiesRegex();

    [GeneratedRegex(@"netflix|spotify|\bhulu\b|disney\+|cinema|movie\s*theater|concert|ticketmaster|\bsteam\b|playstation|\bxbox\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EntertainmentRegex();

    [GeneratedRegex(@"pharmacy|\bcvs\b|walgreens|\bdoctor\b|\bclinic\b|\bhospital\b|medical|\bdental\b|\bdentist\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HealthcareRegex();

    [GeneratedRegex(@"tuition|university|\bcollege\b|\bschool\b|coursera|udemy|student\s*loan", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EducationRegex();

    [GeneratedRegex(@"amazon|\btarget\b|\bebay\b|best\s*buy|\bmall\b|\bretail\b|\bikea\b|clothing", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ShoppingRegex();
}
