// src/BankInfinity.Application/Features/Transactions/Dtos/TransactionDto.cs
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.Features.Transactions.Dtos;

/// <summary><c>CardLast4</c> is set only for purchases paid with a card.</summary>
public sealed record TransactionDto(
    Guid Id,
    Guid AccountId,
    TransactionType Type,
    decimal Amount,
    Currency Currency,
    decimal BalanceAfter,
    string Description,
    ExpenseCategory Category,
    DateTime CreatedAtUtc,
    string? CardLast4)
{
    public static TransactionDto FromEntity(Transaction transaction, string? cardLast4 = null) =>
        new(
            transaction.Id,
            transaction.AccountId,
            transaction.Type,
            transaction.Amount.Amount,
            transaction.Amount.Currency,
            transaction.BalanceAfter.Amount,
            transaction.Description,
            transaction.Category,
            transaction.CreatedAtUtc,
            cardLast4);
}
