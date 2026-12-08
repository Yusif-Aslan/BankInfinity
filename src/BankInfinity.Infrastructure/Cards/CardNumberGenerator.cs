// src/BankInfinity.Infrastructure/Cards/CardNumberGenerator.cs
using BankInfinity.Application.Common.Interfaces.Cards;
using BankInfinity.Domain.ValueObjects;
using Microsoft.Extensions.Options;

namespace BankInfinity.Infrastructure.Cards;

public sealed class CardNumberGenerator(IOptions<CardsOptions> options) : ICardNumberGenerator
{
    public CardNumber Generate() => CardNumber.Generate(options.Value.Bin);
}
