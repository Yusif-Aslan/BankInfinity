// src/BankInfinity.Domain/ValueObjects/ProtectedPan.cs
using BankInfinity.Domain.Exceptions;

namespace BankInfinity.Domain.ValueObjects;

/// <summary>
/// A card number in the only forms the Domain is allowed to hold: last four digits, a keyed hash
/// for lookups and uniqueness, and an opaque ciphertext with the id of the key that produced it.
/// </summary>
public sealed record ProtectedPan
{
    public ProtectedPan(string last4, byte[] hash, byte[] ciphertext, string keyId)
    {
        if (last4 is null || last4.Length != 4 || !last4.All(char.IsAsciiDigit))
            throw new DomainValidationException("The last four card digits are required.");

        if (hash is not { Length: > 0 })
            throw new DomainValidationException("A card number hash is required.");

        if (ciphertext is not { Length: > 0 })
            throw new DomainValidationException("A card number ciphertext is required.");

        if (string.IsNullOrWhiteSpace(keyId))
            throw new DomainValidationException("The encryption key id is required.");

        Last4 = last4;
        Hash = hash;
        Ciphertext = ciphertext;
        KeyId = keyId;
    }

    public string Last4 { get; }

    public byte[] Hash { get; }

    public byte[] Ciphertext { get; }

    public string KeyId { get; }
}
