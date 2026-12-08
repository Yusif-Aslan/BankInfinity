// src/BankInfinity.Api/Contracts/Transactions/CreateCardTransactionRequest.cs
namespace BankInfinity.Api.Contracts.Transactions;

/// <summary>
/// IdempotencyKey is deliberately not here — it comes from the Idempotency-Key header. The account
/// is the card's own, so it is not sent either.
/// </summary>
public sealed record CreateCardTransactionRequest(Guid CardId, decimal Amount, string Description);
