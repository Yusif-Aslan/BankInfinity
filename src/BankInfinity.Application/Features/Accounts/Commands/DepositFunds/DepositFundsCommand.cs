// src/BankInfinity.Application/Features/Accounts/Commands/DepositFunds/DepositFundsCommand.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Features.Transactions.Dtos;

namespace BankInfinity.Application.Features.Accounts.Commands.DepositFunds;

/// <summary>
/// Admin-only "teller" deposit — the only way money enters the system from outside.
/// Idempotent so a double-clicked or retried deposit can never credit twice.
/// </summary>
public sealed record DepositFundsCommand(
    Guid AccountId,
    decimal Amount,
    string Description,
    string IdempotencyKey) : ICommand<TransactionDto>, IIdempotentCommand, ITransactionalCommand;
