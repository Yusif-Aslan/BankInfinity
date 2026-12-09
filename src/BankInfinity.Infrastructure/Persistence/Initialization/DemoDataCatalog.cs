// src/BankInfinity.Infrastructure/Persistence/Initialization/DemoDataCatalog.cs
using BankInfinity.Domain.Enums;

namespace BankInfinity.Infrastructure.Persistence.Initialization;

/// <summary>
/// The fixed demo data set. Times are offsets from midnight UTC <see cref="HistoryDays"/> days
/// before seeding, so the history always covers the last two months. The amounts are chosen so
/// the ledgers end at 12 450.00 PLN (Anna, checking), 30 000.00 PLN (Anna, savings),
/// 1 200.00 EUR (Anna) and 3 200.00 PLN (Piotr).
/// </summary>
public static class DemoDataCatalog
{
    public const int HistoryDays = 60;

    public const decimal SavingsInterestRate = 0.02m;

    public static readonly DemoCustomer Anna = new("Anna Kowalska", "anna.kowalska@demo.bankinfinity.test");

    public static readonly DemoCustomer Piotr = new("Piotr Nowak", "piotr.nowak@demo.bankinfinity.test");

    /// <summary>A fresh sign-up waiting for KYC approval, so she is not back-dated.</summary>
    public static readonly DemoCustomer Ewa = new("Ewa Zielińska", "ewa.zielinska@demo.bankinfinity.test");

    public static readonly TimeSpan PiotrJoinedAt = At(0, 8, 0);

    public static readonly TimeSpan AnnaJoinedAt = At(0, 8, 45);

    public static readonly TimeSpan AnnaCardIssuedAt = At(0, 9, 30);

    public static readonly DemoLedgerEntry PiotrOpeningDeposit =
        new(At(0, 8, 30), DemoEntryKind.Deposit, DemoAccount.PiotrCheckingPln, 2_630.00m, "Opening deposit", ExpenseCategory.Other);

    /// <summary>Anna's history, in chronological order; transfers also write Piotr's leg.</summary>
    public static readonly IReadOnlyList<DemoLedgerEntry> AnnaLedger =
    [
        Deposit(At(0, 9, 0), DemoAccount.AnnaCheckingPln, 3_800.00m, "Opening deposit", ExpenseCategory.Other),
        Deposit(At(0, 9, 5), DemoAccount.AnnaSavingsPln, 30_000.00m, "Opening deposit", ExpenseCategory.Other),
        Deposit(At(0, 9, 10), DemoAccount.AnnaCheckingEur, 1_200.00m, "Opening deposit", ExpenseCategory.Other),
        Card(At(1, 18, 12), 86.40m, "Biedronka Warszawa", ExpenseCategory.Groceries),
        Card(At(2, 8, 41), 24.90m, "Uber trip", ExpenseCategory.Transport),
        Deposit(At(3, 7, 0), DemoAccount.AnnaCheckingPln, 7_200.00m, "Salary - Infinity Software sp. z o.o.", ExpenseCategory.Salary),
        Card(At(4, 21, 3), 43.00m, "Netflix subscription", ExpenseCategory.Entertainment),
        Card(At(5, 17, 26), 132.15m, "Lidl Polska", ExpenseCategory.Groceries),
        Card(At(6, 10, 15), 214.37m, "PGE Obrot electricity bill", ExpenseCategory.Utilities),
        ToPiotr(At(7, 19, 30), 150.00m, "Concert tickets"),
        Card(At(8, 9, 5), 21.50m, "Starbucks Mokotow", ExpenseCategory.Dining),
        Card(At(9, 15, 48), 249.99m, "Zara Arkadia", ExpenseCategory.Shopping),
        Card(At(11, 7, 52), 286.12m, "Orlen fuel station", ExpenseCategory.Transport),
        Card(At(12, 12, 20), 58.70m, "Apteka Gemini pharmacy", ExpenseCategory.Healthcare),
        Card(At(14, 20, 10), 96.00m, "Pizza Hut", ExpenseCategory.Dining),
        Card(At(15, 8, 3), 55.78m, "Zabka convenience store", ExpenseCategory.Groceries),
        Card(At(16, 18, 37), 174.63m, "Kaufland", ExpenseCategory.Groceries),
        Card(At(18, 13, 14), 79.99m, "Empik books", ExpenseCategory.Education),
        FromPiotr(At(19, 22, 5), 60.00m, "Dinner split"),
        Card(At(20, 19, 45), 62.00m, "Cinema City", ExpenseCategory.Entertainment),
        Card(At(22, 6, 30), 689.00m, "LOT Polish Airlines flight", ExpenseCategory.Travel),
        Card(At(24, 11, 0), 89.99m, "Orange Polska internet service", ExpenseCategory.Utilities),
        Card(At(26, 17, 55), 94.27m, "Biedronka Warszawa", ExpenseCategory.Groceries),
        ToPiotr(At(27, 9, 40), 400.00m, "Weekend trip share"),
        Card(At(29, 23, 18), 31.40m, "Bolt ride", ExpenseCategory.Transport),
        Card(At(31, 7, 15), 23.99m, "Spotify Premium", ExpenseCategory.Entertainment),
        Deposit(At(33, 7, 0), DemoAccount.AnnaCheckingPln, 7_200.00m, "Salary - Infinity Software sp. z o.o.", ExpenseCategory.Salary),
        Card(At(34, 18, 2), 118.56m, "Lidl Polska", ExpenseCategory.Groceries),
        Card(At(36, 10, 30), 250.00m, "Lux Med clinic", ExpenseCategory.Healthcare),
        Card(At(38, 20, 25), 142.00m, "Sushi Kushi restaurant", ExpenseCategory.Dining),
        Card(At(40, 14, 10), 412.80m, "IKEA Janki", ExpenseCategory.Shopping),
        Card(At(42, 21, 40), 59.99m, "Udemy course", ExpenseCategory.Education),
        FromPiotr(At(44, 12, 0), 120.00m, "Groceries refund"),
        Card(At(45, 8, 20), 301.45m, "Orlen fuel station", ExpenseCategory.Transport),
        Card(At(47, 16, 35), 820.00m, "Booking.com hotel", ExpenseCategory.Travel),
        Card(At(48, 23, 50), 36.80m, "Uber trip", ExpenseCategory.Transport),
        Card(At(50, 18, 44), 156.32m, "Carrefour Market", ExpenseCategory.Groceries),
        Card(At(53, 8, 12), 18.90m, "Costa Coffee", ExpenseCategory.Dining),
        Card(At(56, 15, 5), 349.00m, "Media Expert", ExpenseCategory.Shopping),
        ToPiotr(At(58, 19, 0), 200.00m, "Birthday gift for Ola")
    ];

    private static TimeSpan At(int day, int hour, int minute) => new(day, hour, minute, 0);

    private static DemoLedgerEntry Deposit(TimeSpan at, DemoAccount account, decimal amount, string description, ExpenseCategory category) =>
        new(at, DemoEntryKind.Deposit, account, amount, description, category);

    private static DemoLedgerEntry Card(TimeSpan at, decimal amount, string merchant, ExpenseCategory category) =>
        new(at, DemoEntryKind.CardPayment, DemoAccount.AnnaCheckingPln, amount, merchant, category);

    private static DemoLedgerEntry ToPiotr(TimeSpan at, decimal amount, string description) =>
        new(at, DemoEntryKind.TransferToPiotr, DemoAccount.AnnaCheckingPln, amount, description, ExpenseCategory.TransferMovement);

    private static DemoLedgerEntry FromPiotr(TimeSpan at, decimal amount, string description) =>
        new(at, DemoEntryKind.TransferFromPiotr, DemoAccount.AnnaCheckingPln, amount, description, ExpenseCategory.TransferMovement);
}

public sealed record DemoCustomer(string FullName, string Email);

public sealed record DemoLedgerEntry(
    TimeSpan At,
    DemoEntryKind Kind,
    DemoAccount Account,
    decimal Amount,
    string Description,
    ExpenseCategory Category);

public enum DemoEntryKind
{
    Deposit = 0,
    CardPayment = 1,
    TransferToPiotr = 2,
    TransferFromPiotr = 3
}

public enum DemoAccount
{
    AnnaCheckingPln = 0,
    AnnaSavingsPln = 1,
    AnnaCheckingEur = 2,
    PiotrCheckingPln = 3
}
