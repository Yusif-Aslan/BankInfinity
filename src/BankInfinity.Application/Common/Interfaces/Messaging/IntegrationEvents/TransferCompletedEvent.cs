// src/BankInfinity.Application/Common/Messaging/IntegrationEvents/TransferCompletedEvent.cs
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.Common.Messaging.IntegrationEvents;

public sealed record TransferCompletedEvent : IntegrationEvent
{
    public override string EventType => "transfer.completed";

    public required Guid TransferGroupId { get; init; }
    public required Guid SenderAccountId { get; init; }
    public required Guid ReceiverAccountId { get; init; }
    public required string SenderAccountNumber { get; init; }
    public required string ReceiverAccountNumber { get; init; }
    public required Guid SenderUserId { get; init; }
    public required Guid ReceiverUserId { get; init; }
    public required decimal Amount { get; init; }
    public required Currency Currency { get; init; }
    public required decimal SenderBalanceAfter { get; init; }
    public required string Description { get; init; }
    public required Guid SenderTransactionId { get; init; }
    public required Guid ReceiverTransactionId { get; init; }
}