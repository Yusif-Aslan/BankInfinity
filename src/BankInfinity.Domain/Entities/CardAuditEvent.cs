// src/BankInfinity.Domain/Entities/CardAuditEvent.cs
using BankInfinity.Domain.Common;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.Exceptions;

namespace BankInfinity.Domain.Entities;

/// <summary>
/// An append-only record of who did what to a card and from where. Never updated or deleted, so
/// it has no behaviour beyond being recorded.
/// </summary>
public sealed class CardAuditEvent : Entity
{
    private CardAuditEvent() { } // EF Core

    private CardAuditEvent(Guid cardId, Guid userId, CardAuditAction action, string? ipAddress, DateTime occurredAtUtc)
    {
        CardId = cardId;
        UserId = userId;
        Action = action;
        IpAddress = ipAddress;
        OccurredAtUtc = occurredAtUtc;
    }

    public Guid CardId { get; private set; }

    /// <summary>The user who acted, which is not always the card holder (an admin closing an account).</summary>
    public Guid UserId { get; private set; }

    public CardAuditAction Action { get; private set; }

    public string? IpAddress { get; private set; }

    public DateTime OccurredAtUtc { get; private set; }

    public static CardAuditEvent Record(
        Guid cardId,
        Guid userId,
        CardAuditAction action,
        string? ipAddress,
        DateTime occurredAtUtc)
    {
        if (cardId == Guid.Empty)
            throw new DomainValidationException("A card audit event needs a card.");

        if (userId == Guid.Empty)
            throw new DomainValidationException("A card audit event needs the acting user.");

        return new CardAuditEvent(cardId, userId, action, string.IsNullOrWhiteSpace(ipAddress) ? null : ipAddress, occurredAtUtc);
    }
}
