// src/BankInfinity.Application/Common/Interfaces/Cards/ICardDataProtector.cs
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Application.Common.Interfaces.Cards;

/// <summary>
/// The only component that holds the card-number keys. Everything outside it sees a card number
/// either in clear for the duration of one call or as a <see cref="ProtectedPan"/>.
/// </summary>
public interface ICardDataProtector
{
    /// <summary>Encrypts under the active key and computes the keyed lookup hash.</summary>
    ProtectedPan Protect(CardNumber cardNumber);

    /// <summary>Decrypts with the key named by <paramref name="keyId"/>, active or retired.</summary>
    CardNumber Unprotect(byte[] ciphertext, string keyId);
}
