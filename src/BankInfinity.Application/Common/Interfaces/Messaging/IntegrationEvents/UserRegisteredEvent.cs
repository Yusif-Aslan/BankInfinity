// src/BankInfinity.Application/Common/Messaging/IntegrationEvents/UserRegisteredEvent.cs
namespace BankInfinity.Application.Common.Messaging.IntegrationEvents;

/// <summary>
/// Carries the verification link's expiry, not the token: events sit in the outbox table, so the
/// consumer generates the token from <see cref="UserId"/> and <see cref="ExpiresAtUtc"/> right
/// before sending the email.
/// </summary>
public sealed record UserRegisteredEvent : IntegrationEvent
{
    public override string EventType => "user.registered";

    public required Guid UserId { get; init; }
    public required string Email { get; init; }
    public required string FullName { get; init; }
    public required DateTime ExpiresAtUtc { get; init; }
}
