// src/BankInfinity.Domain/Events/DomainEvents.cs
using BankInfinity.Domain.Common;
using BankInfinity.Domain.Enums;

namespace BankInfinity.Domain.Events;

/// <summary>Raised by <c>Account.ApplyInterest</c> only when the accrued amount is positive.</summary>
public sealed record InterestAppliedDomainEvent(Guid AccountId, decimal Amount, Currency Currency, DateTime AccruedAtUtc)
    : IDomainEvent
{
    public Guid EventId { get; } = Guid.CreateVersion7();
    public DateTime OccurredOnUtc { get; } = DateTime.UtcNow;
}
