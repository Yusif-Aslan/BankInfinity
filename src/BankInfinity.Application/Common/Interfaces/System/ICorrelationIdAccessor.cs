// src/BankInfinity.Application/Common/Interfaces/System/ICorrelationIdAccessor.cs
namespace BankInfinity.Application.Common.Interfaces.System;

/// <summary>
/// Carries the correlation id across the HTTP boundary and into RabbitMQ message
/// headers, so a transfer and its downstream consumers share one traceable id.
/// </summary>
public interface ICorrelationIdAccessor
{
    string CorrelationId { get; }
}