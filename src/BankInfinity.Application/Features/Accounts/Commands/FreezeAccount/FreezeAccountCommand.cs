// src/BankInfinity.Application/Features/Accounts/Commands/FreezeAccount/FreezeAccountCommand.cs
using BankInfinity.Application.Common.Abstractions;

namespace BankInfinity.Application.Features.Accounts.Commands.FreezeAccount;

public sealed record FreezeAccountCommand(Guid AccountId) : ICommand, ITransactionalCommand;
