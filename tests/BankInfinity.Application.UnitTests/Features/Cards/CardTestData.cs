// tests/BankInfinity.Application.UnitTests/Features/Cards/CardTestData.cs
using BankInfinity.Application.Common.Constants;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Application.UnitTests.Features.Cards;

internal static class CardTestData
{
    public static readonly DateTime Now = new(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);

    public static User Holder(string fullName = "Card Holder") =>
        User.Register(fullName, EmailAddress.Create($"holder-{Guid.NewGuid():N}@example.com"), "hash", TermsOfService.CurrentVersion, Now);

    public static ProtectedPan Pan(string last4 = "4242") =>
        new(last4, Guid.NewGuid().ToByteArray(), [1, 2, 3], "k1");

    public static Card IssueCard(User holder, Account? account = null) =>
        Card.Issue(account ?? Account.Open(holder.Id, AccountType.Checking, Currency.Pln), holder, Pan(), 0, Now);
}
