// src/BankInfinity.Domain/ValueObjects/CardNumber.cs
using System.Security.Cryptography;
using BankInfinity.Domain.Exceptions;

namespace BankInfinity.Domain.ValueObjects;

/// <summary>
/// A 16-digit primary account number (ISO/IEC 7812): issuer BIN + random account digits + a Luhn
/// check digit. The account digits come from a CSPRNG so a valid neighbouring card number cannot be
/// guessed from an issued one.
/// </summary>
public sealed record CardNumber
{
    public const int Length = 16;
    private const int MinBinLength = 6;
    private const int MaxBinLength = 8;
    private const int VisibleDigits = 4;

    private CardNumber(string value) => Value = value;

    public string Value { get; }

    public string Last4 => Value[^VisibleDigits..];

    public static CardNumber Generate(string bin)
    {
        if (bin is null || bin.Length is < MinBinLength or > MaxBinLength || !bin.All(char.IsAsciiDigit))
            throw new DomainValidationException($"A BIN must be {MinBinLength} to {MaxBinLength} digits.");

        var payload = new char[Length - 1];
        bin.CopyTo(0, payload, 0, bin.Length);

        for (var i = bin.Length; i < payload.Length; i++)
            payload[i] = (char)('0' + RandomNumberGenerator.GetInt32(10));

        return new CardNumber(new string(payload) + (char)('0' + ComputeCheckDigit(payload)));
    }

    public static CardNumber Create(string? value)
    {
        if (value is null
            || value.Length != Length
            || !value.All(char.IsAsciiDigit)
            || ComputeCheckDigit(value.AsSpan(0, Length - 1)) != value[^1] - '0')
        {
            throw new DomainValidationException("A card number must be 16 digits with a valid Luhn check digit.");
        }

        return new CardNumber(value);
    }

    // Masked so a card number that reaches a log line or an exception message never leaks in full.
    public override string ToString() => new string('*', Length - VisibleDigits) + Last4;

    // Luhn (mod 10): starting from the digit next to the check digit, every second digit is doubled.
    private static int ComputeCheckDigit(ReadOnlySpan<char> payload)
    {
        var sum = 0;

        for (var i = 0; i < payload.Length; i++)
        {
            var digit = payload[payload.Length - 1 - i] - '0';

            if (i % 2 == 0)
            {
                digit *= 2;

                if (digit > 9)
                    digit -= 9;
            }

            sum += digit;
        }

        return (10 - (sum % 10)) % 10;
    }
}
