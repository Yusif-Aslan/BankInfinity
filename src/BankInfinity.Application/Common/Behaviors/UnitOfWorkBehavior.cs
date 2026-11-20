// src/BankInfinity.Application/Common/Behaviors/UnitOfWorkBehavior.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Exceptions;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using MediatR;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Application.Common.Behaviors;

/// <summary>
/// Wraps <see cref="ITransactionalCommand"/> handlers in a database transaction.
/// Commands needing explicit lock ordering or publish-after-commit semantics opt out
/// and drive <see cref="IUnitOfWork"/> themselves — see <c>TransferFundsCommandHandler</c>.
/// </summary>
public sealed class UnitOfWorkBehavior<TRequest, TResponse>(
    IUnitOfWork unitOfWork,
    ILogger<UnitOfWorkBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (request is not ITransactionalCommand transactionalCommand || unitOfWork.HasActiveTransaction)
            return await next().ConfigureAwait(false);

        await using var transaction = await unitOfWork
            .BeginTransactionAsync(transactionalCommand.IsolationLevel, cancellationToken)
            .ConfigureAwait(false);

        try
        {
            var response = await next().ConfigureAwait(false);

            if (response.IsFailure)
            {
                await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                return response;
            }

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

            return response;
        }
        catch (ConcurrencyConflictException ex)
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);

            logger.LogWarning(ex, "Concurrency conflict in {RequestName}", typeof(TRequest).Name);

            return CreateFailure(Error.Conflict(
                ErrorCodes.Account.ConcurrencyConflict,
                "The record was modified by another operation. Retry with the same Idempotency-Key."));
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private static TResponse CreateFailure(Error error)
    {
        if (typeof(TResponse) == typeof(Result))
            return (TResponse)(object)Result.Failure(error);

        var valueType = typeof(TResponse).GetGenericArguments()[0];
        var failureMethod = typeof(Result)
            .GetMethods()
            .First(m => m is { Name: nameof(Result.Failure), IsGenericMethodDefinition: true })
            .MakeGenericMethod(valueType);

        return (TResponse)failureMethod.Invoke(null, [error])!;
    }
}