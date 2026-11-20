// src/BankInfinity.Application/Features/Transactions/Commands/CreateCardTransaction/CreateCardTransactionCommand.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Features.Transactions.Dtos;

namespace BankInfinity.Application.Features.Transactions.Commands.CreateCardTransaction;

public sealed record CreateCardTransactionCommand(
    Guid AccountId,
    decimal Amount,
    string Description,
    string IdempotencyKey) : ICommand<TransactionDto>, IIdempotentCommand, ITransactionalCommand;
