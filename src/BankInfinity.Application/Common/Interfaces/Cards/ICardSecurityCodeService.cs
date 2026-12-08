// src/BankInfinity.Application/Common/Interfaces/Cards/ICardSecurityCodeService.cs
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Application.Common.Interfaces.Cards;

/// <summary>
/// Derives the 3-digit security code on demand from the card number and expiry, so it never has
/// to be stored.
/// </summary>
public interface ICardSecurityCodeService
{
    string DeriveSecurityCode(CardNumber cardNumber, int expiryMonth, int expiryYear);
}
