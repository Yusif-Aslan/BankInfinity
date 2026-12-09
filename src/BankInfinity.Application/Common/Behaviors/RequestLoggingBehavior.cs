// src/BankInfinity.Application/Common/Behaviors/RequestLoggingBehavior.cs
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Models;
using MediatR;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Application.Common.Behaviors;

public sealed class RequestLoggingBehavior<TRequest, TResponse>(
    ILogger<RequestLoggingBehavior<TRequest, TResponse>> logger,
    ICurrentUserService currentUser,
    ICorrelationIdAccessor correlationIdAccessor)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;

        using var scope = logger.BeginScope(new Dictionary<string, object>
        {
            ["RequestName"] = requestName,
            ["CorrelationId"] = correlationIdAccessor.CorrelationId,
            ["UserId"] = currentUser.UserId?.ToString() ?? "anonymous"
        });

        logger.LogInformation("Handling {RequestName}", requestName);

        var response = await next(cancellationToken).ConfigureAwait(false);

        if (response.IsSuccess)
        {
            logger.LogInformation("Handled {RequestName} successfully", requestName);
        }
        else
        {
            logger.LogWarning(
                "{RequestName} failed with {ErrorCode} ({ErrorType}): {ErrorMessage}",
                requestName,
                response.Error!.Code,
                response.Error.Type,
                response.Error.Message);
        }

        return response;
    }
}