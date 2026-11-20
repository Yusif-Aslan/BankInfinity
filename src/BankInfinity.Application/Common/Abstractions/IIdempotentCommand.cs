// src/BankInfinity.Application/Common/Abstractions/IIdempotentCommand.cs
namespace BankInfinity.Application.Common.Abstractions;

/// <summary>
/// Opt-in marker for financial commands guarded by an Idempotency-Key header.
/// <see cref="Behaviors.IdempotencyBehavior{TRequest,TResponse}"/> intercepts these.
/// </summary>
public interface IIdempotentCommand
{
    string IdempotencyKey { get; }
}