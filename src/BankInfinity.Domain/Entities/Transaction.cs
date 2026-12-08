// src/BankInfinity.Domain/Entities/Transaction.cs
using BankInfinity.Domain.Common;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Domain.Entities;

/// <summary>
/// A ledger entry. Constructible only via <see cref="Create"/>, which in turn is only called
/// from <c>Account.Debit</c>/<c>Account.Credit</c>/<c>Account.ApplyInterest</c> — this keeps
/// balance mutation and ledger write atomic within a single aggregate operation.
/// </summary>
public sealed class Transaction : AuditableEntity, IAggregateRoot
{
    private Transaction() { } // EF Core

    private Transaction(
        Guid accountId,
        TransactionType type,
        Money amount,
        Money balanceAfter,
        string description,
        Guid? transferGroupId,
        Guid? cardId)
    {
        AccountId = accountId;
        Type = type;
        Amount = amount;
        BalanceAfter = balanceAfter;
        Description = description;
        TransferGroupId = transferGroupId;
        CardId = cardId;
        Category = ExpenseCategory.Uncategorized;
    }

    public Guid AccountId { get; private set; }

    public TransactionType Type { get; private set; }

    public Money Amount { get; private set; }

    public Money BalanceAfter { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public Guid? TransferGroupId { get; private set; }

    /// <summary>The card a purchase was paid with; null for every other kind of entry.</summary>
    public Guid? CardId { get; private set; }

    public ExpenseCategory Category { get; private set; }

    internal static Transaction Create(
        Guid accountId,
        TransactionType type,
        Money amount,
        Money balanceAfter,
        string description,
        Guid? transferGroupId,
        Guid? cardId = null) =>
        new(accountId, type, amount, balanceAfter, description, transferGroupId, cardId);

    /// <summary>Set synchronously by the deterministic rule-based categorizer at creation time.</summary>
    public void ApplyCategory(ExpenseCategory category) => Category = category;
}
