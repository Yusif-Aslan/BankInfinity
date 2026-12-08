// src/BankInfinity.Application/Features/Cards/Dtos/CardDto.cs
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.Features.Cards.Dtos;

/// <summary>Masked view of a card: never carries the full number or the security code.</summary>
public sealed record CardDto(
    Guid Id,
    Guid AccountId,
    string Iban,
    string Last4,
    int ExpiryMonth,
    int ExpiryYear,
    CardStatus Status,
    string CardholderName)
{
    public static CardDto FromEntity(Card card, string iban) =>
        new(
            card.Id,
            card.AccountId,
            iban,
            card.Last4,
            card.ExpiryMonth,
            card.ExpiryYear,
            card.Status,
            card.CardholderName);
}
