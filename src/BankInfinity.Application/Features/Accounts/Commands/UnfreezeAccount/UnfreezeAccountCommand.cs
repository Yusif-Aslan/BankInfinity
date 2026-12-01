// src/BankInfinity.Application/Features/Accounts/Commands/UnfreezeAccount/UnfreezeAccountCommand.cs
using BankInfinity.Application.Common.Abstractions;

namespace BankInfinity.Application.Features.Accounts.Commands.UnfreezeAccount;

public sealed record UnfreezeAccountCommand(Guid AccountId) : ICommand, ITransactionalCommand;
