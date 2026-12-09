// src/BankInfinity.Application/Common/Behaviors/ValidationBehavior.cs
using BankInfinity.Application.Common.Models;
using FluentValidation;
using MediatR;

namespace BankInfinity.Application.Common.Behaviors;

/// <summary>
/// Runs all registered <see cref="IValidator{T}"/> instances for the request in parallel and
/// aggregates failures into a single <see cref="Error.Validation"/> — never throws. Sits
/// outside <see cref="IdempotencyBehavior{TRequest,TResponse}"/> so a malformed payload never
/// burns an idempotency key.
/// </summary>
public sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (!validators.Any())
            return await next(cancellationToken).ConfigureAwait(false);

        var context = new ValidationContext<TRequest>(request);

        var validationResults = await Task.WhenAll(
                validators.Select(validator => validator.ValidateAsync(context, cancellationToken)))
            .ConfigureAwait(false);

        var failures = validationResults
            .SelectMany(result => result.Errors)
            .ToList();

        if (failures.Count == 0)
            return await next(cancellationToken).ConfigureAwait(false);

        var details = failures
            .GroupBy(failure => failure.PropertyName)
            .ToDictionary(
                group => group.Key,
                group => group.Select(failure => failure.ErrorMessage).ToArray());

        var error = Error.Validation(
            ErrorCodes.Common.Validation,
            "One or more validation errors occurred.",
            details);

        return CreateFailure(error);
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
