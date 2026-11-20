// src/BankInfinity.Application/Common/Exceptions/ApplicationExceptions.cs
namespace BankInfinity.Application.Common.Exceptions;

/// <summary>
/// Raised by <c>IUnitOfWork.SaveChangesAsync</c> when a RowVersion token no longer matches.
/// Infrastructure translates EF Core's DbUpdateConcurrencyException into this so the
/// Application layer stays free of any ORM dependency.
/// </summary>
public sealed class ConcurrencyConflictException(string message, Exception? innerException = null)
    : Exception(message, innerException)
{
}

/// <summary>Raised when an infrastructure dependency (RabbitMQ, Groq, SMTP) is unreachable.</summary>
public sealed class ExternalServiceException(string serviceName, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public string ServiceName { get; } = serviceName;
}