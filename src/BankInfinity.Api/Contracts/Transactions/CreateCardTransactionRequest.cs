// src/BankInfinity.Api/Contracts/Transactions/CreateCardTransactionRequest.cs
namespace BankInfinity.Api.Contracts.Transactions;

/// <summary>IdempotencyKey is deliberately not here — it comes from the Idempotency-Key header.</summary>
public sealed record CreateCardTransactionRequest(decimal Amount, string Description);
