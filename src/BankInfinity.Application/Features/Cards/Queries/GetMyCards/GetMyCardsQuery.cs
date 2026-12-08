// src/BankInfinity.Application/Features/Cards/Queries/GetMyCards/GetMyCardsQuery.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Features.Cards.Dtos;

namespace BankInfinity.Application.Features.Cards.Queries.GetMyCards;

public sealed record GetMyCardsQuery : IQuery<IReadOnlyList<CardDto>>;
