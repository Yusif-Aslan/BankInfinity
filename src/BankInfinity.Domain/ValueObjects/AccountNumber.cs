// src/BankInfinity.Domain/ValueObjects/AccountNumber.cs
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using BankInfinity.Domain.Exceptions;

namespace BankInfinity.Domain.ValueObjects;

/// <summary>
/// "BI" + 8 CSPRNG digits + a Luhn check digit. Generated numbers are non-sequential and
/// therefore non-enumerable — an attacker cannot guess a valid neighbouring account number.
/// </summary>
public sealed partial record AccountNumber
{
    private const string Prefix = "BI";
    private const int RandomDigitCount = 8;

    private AccountNumber(string value) => Value = value;

    public string Value { get; }

    public static AccountNumber Generate()
    {
        var digits = new char[RandomDigitCount];

        for (var i = 0; i < RandomDigitCount; i++)
            digits[i] = (char)('0' + RandomNumberGenerator.GetInt32(10));

        var digitString = new string(digits);
        var checkDigit = ComputeLuhnCheckDigit(digitString);

        return new AccountNumber($"{Prefix}{digitString}{checkDigit}");
    }

    public static AccountNumber Create(string? value)
    {
        if (!TryParse(value, out var accountNumber))
            throw new InvalidAccountNumberException(value ?? string.Empty);

        return accountNumber;
    }

    public static bool TryParse(string? value, out AccountNumber accountNumber)
    {
        accountNumber = null!;

        if (string.IsNullOrWhiteSpace(value) || !AccountNumberRegex().IsMatch(value))
            return false;

        var payload = value[Prefix.Length..];
        var digits = payload[..RandomDigitCount];
        var providedCheckDigit = payload[RandomDigitCount];

        if (ComputeLuhnCheckDigit(digits) != providedCheckDigit)
            return false;

        accountNumber = new AccountNumber(value);
        return true;
    }

    private static char ComputeLuhnCheckDigit(string digits)
    {
        var sum = 0;
        var doubleThisDigit = true; // rightmost payload digit is doubled first

        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var digit = digits[i] - '0';

            if (doubleThisDigit)
            {
                digit *= 2;

                if (digit > 9)
                    digit -= 9;
            }

            sum += digit;
            doubleThisDigit = !doubleThisDigit;
        }

        var checkDigit = (10 - (sum % 10)) % 10;
        return (char)('0' + checkDigit);
    }

    public override string ToString() => Value;

    [GeneratedRegex(@"^BI\d{9}$", RegexOptions.CultureInvariant)]
    private static partial Regex AccountNumberRegex();
}
