// src/BankInfinity.Application/Features/Accounts/Commands/CloseAccount/CloseAccountCommand.cs
using BankInfinity.Application.Common.Abstractions;

namespace BankInfinity.Application.Features.Accounts.Commands.CloseAccount;

public sealed record CloseAccountCommand(Guid AccountId, string? IpAddress) : ICommand, ITransactionalCommand;
