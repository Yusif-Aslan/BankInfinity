// src/BankInfinity.Domain/Common/BankIdentity.cs
namespace BankInfinity.Domain.Common;

/// <summary>
/// The bank's place in the Polish clearing system. The 8-digit sort code (numer rozliczeniowy)
/// is bank id + branch id + a weighted check digit, so it is derived here rather than typed in.
/// </summary>
public static class BankIdentity
{
    public const string CountryCode = "PL";
    public const string BankId = "471";
    public const string BranchId = "0001";

    public static readonly string SortCode = BankId + BranchId + ComputeSortCodeCheckDigit(BankId + BranchId);

    private static ReadOnlySpan<int> SortCodeWeights => [3, 9, 7, 1, 3, 9, 7];

    /// <summary>Check digit over the first seven sort-code digits: (10 - weighted sum mod 10) mod 10.</summary>
    public static char ComputeSortCodeCheckDigit(ReadOnlySpan<char> firstSevenDigits)
    {
        if (firstSevenDigits.Length != SortCodeWeights.Length)
            throw new ArgumentException("Exactly seven sort-code digits are required.", nameof(firstSevenDigits));

        var sum = 0;

        for (var i = 0; i < SortCodeWeights.Length; i++)
            sum += (firstSevenDigits[i] - '0') * SortCodeWeights[i];

        return (char)('0' + (10 - (sum % 10)) % 10);
    }
}
