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

/// <summary>
/// Raised by <c>IUnitOfWork.SaveChangesAsync</c> when a unique index or constraint rejects the
/// write — the database-level backstop for check-then-insert races. Carries only the constraint
/// name so the Application layer can map it to an error without any ORM or provider dependency.
/// </summary>
public sealed class UniqueConstraintViolationException(string constraintName, Exception? innerException = null)
    : Exception($"Unique constraint '{constraintName}' was violated.", innerException)
{
    public string ConstraintName { get; } = constraintName;
}

/// <summary>Raised when an infrastructure dependency (RabbitMQ, Groq, SMTP) is unreachable.</summary>
public sealed class ExternalServiceException(string serviceName, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public string ServiceName { get; } = serviceName;
}