// src/BankInfinity.Application/Common/Interfaces/Cards/ICardNumberGenerator.cs
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Application.Common.Interfaces.Cards;

/// <summary>Generates a new random card number under the configured issuer BIN.</summary>
public interface ICardNumberGenerator
{
    CardNumber Generate();
}
