// src/BankInfinity.Application/Features/Cards/Commands/TerminateCard/TerminateCardCommand.cs
using BankInfinity.Application.Common.Abstractions;

namespace BankInfinity.Application.Features.Cards.Commands.TerminateCard;

public sealed record TerminateCardCommand(Guid CardId, string? IpAddress) : ICommand, ITransactionalCommand;
