// src/BankInfinity.Domain/Common/IDomainEvent.cs
namespace BankInfinity.Domain.Common;

/// <summary>
/// Domain-layer event contract. Deliberately independent of MediatR's <c>INotification</c> —
/// Domain has zero package references. Infrastructure bridges these to MediatR notifications
/// when dispatching after <c>SaveChanges</c> succeeds.
/// </summary>
public interface IDomainEvent
{
    Guid EventId { get; }
    DateTime OccurredOnUtc { get; }
}
