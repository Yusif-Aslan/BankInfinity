// src/BankInfinity.Domain/ValueObjects/Iban.cs
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using BankInfinity.Domain.Common;
using BankInfinity.Domain.Exceptions;

namespace BankInfinity.Domain.ValueObjects;

/// <summary>
/// Polish IBAN (ISO 13616): "PL" + 2 check digits + 8-digit sort code + 16-digit account part.
/// The account part comes from a CSPRNG, so issued IBANs are non-sequential and a valid
/// neighbouring account cannot be guessed. Value is the electronic format (no spaces).
/// </summary>
public sealed record Iban
{
    private const int IbanLength = 28;
    private const int NrbLength = 26;
    private const int CheckDigitsStart = 2;
    private const int SortCodeStart = 4;
    private const int SortCodeLength = 8;
    private const int AccountPartLength = 16;
    private const int GroupSize = 4;

    // ISO 7064 letter-to-number mapping of "PL": P = 25, L = 21.
    private const string CountryCodeAsDigits = "2521";

    private Iban(string value) => Value = value;

    public string Value { get; }

    public string SortCode => Value.Substring(SortCodeStart, SortCodeLength);

    public static Iban Generate()
    {
        var accountPart = new char[AccountPartLength];

        for (var i = 0; i < AccountPartLength; i++)
            accountPart[i] = (char)('0' + RandomNumberGenerator.GetInt32(10));

        var bban = BankIdentity.SortCode + new string(accountPart);

        return new Iban(BankIdentity.CountryCode + ComputeCheckDigits(bban) + bban);
    }

    public static Iban Create(string? value)
    {
        if (!TryParse(value, out var iban))
            throw new InvalidIbanException(value ?? string.Empty);

        return iban;
    }

    /// <summary>
    /// Accepts what people paste: spaces, lower case, and the 26-digit domestic NRB form
    /// without the country code.
    /// </summary>
    public static bool TryParse(string? value, out Iban iban)
    {
        iban = null!;

        if (string.IsNullOrWhiteSpace(value))
            return false;

        var compact = string.Concat(value.Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();

        if (compact.Length == NrbLength && compact.All(char.IsAsciiDigit))
            compact = BankIdentity.CountryCode + compact;

        if (compact.Length != IbanLength
            || !compact.StartsWith(BankIdentity.CountryCode, StringComparison.Ordinal)
            || !compact[CheckDigitsStart..].All(char.IsAsciiDigit))
            return false;

        // ISO 13616 reserves 00, 01 and 99; a computed pair is always within 02..98.
        var checkDigits = int.Parse(compact.AsSpan(CheckDigitsStart, 2), CultureInfo.InvariantCulture);

        if (checkDigits is < 2 or > 98)
            return false;

        if (Mod97(compact.AsSpan(SortCodeStart), compact.AsSpan(CheckDigitsStart, 2)) != 1)
            return false;

        var sortCode = compact.AsSpan(SortCodeStart, SortCodeLength);

        if (BankIdentity.ComputeSortCodeCheckDigit(sortCode[..^1]) != sortCode[^1])
            return false;

        iban = new Iban(compact);
        return true;
    }

    /// <summary>"PL61 1090 1014 0000 0712 1981 2874" — the paper format, groups of four.</summary>
    public string ToDisplayString()
    {
        var builder = new StringBuilder(IbanLength + (IbanLength / GroupSize));

        for (var i = 0; i < Value.Length; i += GroupSize)
        {
            if (i > 0)
                builder.Append(' ');

            builder.Append(Value, i, Math.Min(GroupSize, Value.Length - i));
        }

        return builder.ToString();
    }

    public override string ToString() => Value;

    // ISO 7064 mod 97-10: 98 - (BBAN + country digits + "00") mod 97.
    private static string ComputeCheckDigits(string bban) =>
        (98 - Mod97(bban, "00")).ToString("D2", CultureInfo.InvariantCulture);

    // The rearranged IBAN (BBAN + country digits + check digits) is a 30-digit number; folding it
    // digit by digit keeps every intermediate value below 970.
    private static int Mod97(ReadOnlySpan<char> bban, ReadOnlySpan<char> checkDigits)
    {
        var remainder = Fold(0, bban);
        remainder = Fold(remainder, CountryCodeAsDigits);
        return Fold(remainder, checkDigits);

        static int Fold(int remainder, ReadOnlySpan<char> digits)
        {
            foreach (var digit in digits)
                remainder = ((remainder * 10) + (digit - '0')) % 97;

            return remainder;
        }
    }
}
