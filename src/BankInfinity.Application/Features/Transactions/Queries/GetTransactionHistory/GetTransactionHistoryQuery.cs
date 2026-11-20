// src/BankInfinity.Application/Features/Transactions/Queries/GetTransactionHistory/GetTransactionHistoryQuery.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Transactions.Dtos;

namespace BankInfinity.Application.Features.Transactions.Queries.GetTransactionHistory;

/// <summary>Cursor/keyset-paginated — offset pagination is never used for transaction history.</summary>
public sealed record GetTransactionHistoryQuery(Guid AccountId, CursorRequest Cursor)
    : IQuery<CursorPagedResult<TransactionDto>>;
