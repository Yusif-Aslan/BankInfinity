// src/BankInfinity.Application/Common/Messaging/IntegrationEvents/PasswordResetRequestedEvent.cs
namespace BankInfinity.Application.Common.Messaging.IntegrationEvents;

public sealed record PasswordResetRequestedEvent : IntegrationEvent
{
    public override string EventType => "user.password-reset-requested";

    public required Guid UserId { get; init; }
    public required string Email { get; init; }
    public required string FullName { get; init; }
    public required string ResetToken { get; init; }
}
