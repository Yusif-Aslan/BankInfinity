// src/BankInfinity.Application/Common/Messaging/IntegrationEvents/InterestAppliedEvent.cs
namespace BankInfinity.Application.Common.Messaging.IntegrationEvents;

public sealed record InterestAppliedEvent : IntegrationEvent
{
    public override string EventType => "account.interest_applied";

    public required Guid AccountId { get; init; }
    public required Guid UserId { get; init; }
    public required decimal InterestAmount { get; init; }
    public required decimal NewBalance { get; init; }
    public required DateTime AccrualDateUtc { get; init; }
}