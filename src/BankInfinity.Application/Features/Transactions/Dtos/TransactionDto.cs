// src/BankInfinity.Application/Features/Transactions/Dtos/TransactionDto.cs
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.Features.Transactions.Dtos;

public sealed record TransactionDto(
    Guid Id,
    Guid AccountId,
    TransactionType Type,
    decimal Amount,
    Currency Currency,
    decimal BalanceAfter,
    string Description,
    ExpenseCategory Category,
    DateTime CreatedAtUtc)
{
    public static TransactionDto FromEntity(Transaction transaction) =>
        new(
            transaction.Id,
            transaction.AccountId,
            transaction.Type,
            transaction.Amount.Amount,
            transaction.Amount.Currency,
            transaction.BalanceAfter.Amount,
            transaction.Description,
            transaction.Category,
            transaction.CreatedAtUtc);
}
