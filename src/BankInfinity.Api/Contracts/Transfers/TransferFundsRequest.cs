// src/BankInfinity.Api/Contracts/Transfers/TransferFundsRequest.cs
namespace BankInfinity.Api.Contracts.Transfers;

/// <summary>IdempotencyKey is deliberately not here — it comes from the Idempotency-Key header.</summary>
public sealed record TransferFundsRequest(Guid SenderAccountId, Guid ReceiverAccountId, decimal Amount, string Description);
