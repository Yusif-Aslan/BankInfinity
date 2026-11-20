// src/BankInfinity.Api/Contracts/Accounts/DepositFundsRequest.cs
namespace BankInfinity.Api.Contracts.Accounts;

/// <summary>IdempotencyKey is deliberately not here — it comes from the Idempotency-Key header.</summary>
public sealed record DepositFundsRequest(decimal Amount, string Description);
