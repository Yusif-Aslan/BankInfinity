// src/BankInfinity.Application/Common/Interfaces/Categorization/ITransactionCategorizer.cs
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.Common.Interfaces.Categorization;

/// <summary>
/// Deterministic, synchronous expense categorization (no AI, no messaging).
/// Implementations must be pure: same input always yields the same
/// category, no I/O, no clock access, no randomness.
/// </summary>
public interface ITransactionCategorizer
{
    ExpenseCategory Categorize(string description, decimal amount, TransactionType type);
}
