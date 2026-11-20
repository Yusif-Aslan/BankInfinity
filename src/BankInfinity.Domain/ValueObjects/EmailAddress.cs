// src/BankInfinity.Domain/ValueObjects/EmailAddress.cs
using System.Text.RegularExpressions;
using BankInfinity.Domain.Exceptions;

namespace BankInfinity.Domain.ValueObjects;

/// <summary>Normalised (trimmed, lowercased) and self-validating on construction.</summary>
public sealed partial record EmailAddress
{
    private EmailAddress(string value) => Value = value;

    public string Value { get; }

    public static EmailAddress Create(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new InvalidEmailAddressException(email ?? string.Empty);

        var normalized = email.Trim().ToLowerInvariant();

        if (!EmailRegex().IsMatch(normalized))
            throw new InvalidEmailAddressException(email);

        return new EmailAddress(normalized);
    }

    public override string ToString() => Value;

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant)]
    private static partial Regex EmailRegex();
}
