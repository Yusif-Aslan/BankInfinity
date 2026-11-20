// src/BankInfinity.Application/Common/Abstractions/ITransactionalCommand.cs
using System.Data;

namespace BankInfinity.Application.Common.Abstractions;

/// <summary>
/// Opt-in marker for commands that should be implicitly wrapped in a database
/// transaction by <see cref="Behaviors.UnitOfWorkBehavior{TRequest,TResponse}"/>.
/// Commands that need fine-grained control (row lock ordering, publish-after-commit)
/// deliberately do NOT implement this and manage their own transaction instead —
/// see <c>TransferFundsCommandHandler</c>.
/// </summary>
public interface ITransactionalCommand
{
    IsolationLevel IsolationLevel => IsolationLevel.ReadCommitted;
}