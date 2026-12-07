// src/BankInfinity.Application/Common/Messaging/IntegrationEvents/PasswordResetRequestedEvent.cs
namespace BankInfinity.Application.Common.Messaging.IntegrationEvents;

/// <summary>
/// Carries the reset link's expiry, not the token: events sit in the outbox table, so the
/// consumer generates the token from the user's current password hash right before sending.
/// </summary>
public sealed record PasswordResetRequestedEvent : IntegrationEvent
{
    public override string EventType => "user.password-reset-requested";

    public required Guid UserId { get; init; }
    public required string Email { get; init; }
    public required string FullName { get; init; }
    public required DateTime ExpiresAtUtc { get; init; }
}
