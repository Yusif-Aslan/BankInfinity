// src/BankInfinity.Application/Features/Cards/Commands/UnfreezeCard/UnfreezeCardCommand.cs
using BankInfinity.Application.Common.Abstractions;

namespace BankInfinity.Application.Features.Cards.Commands.UnfreezeCard;

public sealed record UnfreezeCardCommand(Guid CardId) : ICommand, ITransactionalCommand;
