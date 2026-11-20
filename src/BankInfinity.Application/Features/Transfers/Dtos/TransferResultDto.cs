// src/BankInfinity.Application/Features/Transfers/Dtos/TransferResultDto.cs
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.Features.Transfers.Dtos;

public sealed record TransferResultDto(
    Guid TransferGroupId,
    Guid SenderTransactionId,
    Guid ReceiverTransactionId,
    Guid SenderAccountId,
    Guid ReceiverAccountId,
    decimal Amount,
    Currency Currency,
    decimal SenderBalanceAfter,
    DateTime CompletedAtUtc);