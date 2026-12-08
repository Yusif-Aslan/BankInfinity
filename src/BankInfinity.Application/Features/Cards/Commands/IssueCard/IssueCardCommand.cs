// src/BankInfinity.Application/Features/Cards/Commands/IssueCard/IssueCardCommand.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Features.Cards.Dtos;

namespace BankInfinity.Application.Features.Cards.Commands.IssueCard;

public sealed record IssueCardCommand(Guid AccountId, string? IpAddress) : ICommand<CardDto>, ITransactionalCommand;
