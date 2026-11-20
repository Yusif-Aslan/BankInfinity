// src/BankInfinity.Application/Common/Messaging/IntegrationEvents/UserRegisteredEvent.cs
namespace BankInfinity.Application.Common.Messaging.IntegrationEvents;

public sealed record UserRegisteredEvent : IntegrationEvent
{
    public override string EventType => "user.registered";

    public required Guid UserId { get; init; }
    public required string Email { get; init; }
    public required string FullName { get; init; }
    public required string VerificationCode { get; init; }
}