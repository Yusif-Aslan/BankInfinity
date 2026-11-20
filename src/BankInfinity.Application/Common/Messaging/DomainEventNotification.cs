// src/BankInfinity.Application/Common/Messaging/DomainEventNotification.cs
using BankInfinity.Domain.Common;
using MediatR;

namespace BankInfinity.Application.Common.Messaging;

/// <summary>
/// Bridges a Domain-layer <see cref="IDomainEvent"/> (which has zero package references,
/// so it cannot implement MediatR's <c>INotification</c> itself) into the MediatR pipeline.
/// Published by Infrastructure's <c>DispatchDomainEventsInterceptor</c> after SaveChanges
/// succeeds.
/// </summary>
public sealed record DomainEventNotification<TDomainEvent>(TDomainEvent DomainEvent) : INotification
    where TDomainEvent : IDomainEvent;
