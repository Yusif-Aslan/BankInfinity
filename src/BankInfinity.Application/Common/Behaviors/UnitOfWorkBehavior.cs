// src/BankInfinity.Application/Common/Behaviors/UnitOfWorkBehavior.cs
using System.Collections.Frozen;
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Exceptions;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using MediatR;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Application.Common.Behaviors;

/// <summary>
/// Wraps <see cref="ITransactionalCommand"/> handlers in a database transaction.
/// Commands needing explicit lock ordering or their own isolation level opt out
/// and drive <see cref="IUnitOfWork"/> themselves — see <c>TransferFundsCommandHandler</c>.
/// </summary>
public sealed class UnitOfWorkBehavior<TRequest, TResponse>(
    IUnitOfWork unitOfWork,
    ILogger<UnitOfWorkBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    // Unique indexes that back a check-then-insert rule in a handler: losing the race surfaces as
    // the same error the handler's own check would have returned. Names missing here are bugs and
    // are rethrown.
    private static readonly FrozenDictionary<string, Error> UniqueConstraintErrors = new Dictionary<string, Error>
    {
        ["IX_Accounts_UserId_Type_Currency_Open"] = Error.Conflict(
            ErrorCodes.Account.AlreadyExists,
            "You already have an open account of this type and currency."),
        ["IX_Cards_PanHash"] = Error.Conflict(
            ErrorCodes.Card.IssueConflict,
            "The card could not be issued. Please try again.")
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (request is not ITransactionalCommand transactionalCommand || unitOfWork.HasActiveTransaction)
            return await next(cancellationToken).ConfigureAwait(false);

        await using var transaction = await unitOfWork
            .BeginTransactionAsync(transactionalCommand.IsolationLevel, cancellationToken)
            .ConfigureAwait(false);

        try
        {
            var response = await next(cancellationToken).ConfigureAwait(false);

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
        catch (UniqueConstraintViolationException ex) when (UniqueConstraintErrors.TryGetValue(ex.ConstraintName, out var error))
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);

            logger.LogWarning(ex, "Unique constraint {ConstraintName} rejected {RequestName}", ex.ConstraintName, typeof(TRequest).Name);

            return CreateFailure(error);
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