// src/BankInfinity.Application/Features/Cards/Commands/FreezeCard/FreezeCardCommand.cs
using BankInfinity.Application.Common.Abstractions;

namespace BankInfinity.Application.Features.Cards.Commands.FreezeCard;

public sealed record FreezeCardCommand(Guid CardId, string? IpAddress) : ICommand, ITransactionalCommand;
