// src/BankInfinity.Application/Common/Behaviors/PerformanceBehavior.cs
using System.Diagnostics;
using BankInfinity.Application.Common.Models;
using MediatR;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Application.Common.Behaviors;

public sealed class PerformanceBehavior<TRequest, TResponse>(
    ILogger<PerformanceBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    private const long SlowRequestThresholdMs = 500;

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        try
        {
            return await next(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            stopwatch.Stop();

            if (stopwatch.ElapsedMilliseconds > SlowRequestThresholdMs)
            {
                logger.LogWarning(
                    "Slow request: {RequestName} took {ElapsedMilliseconds} ms (threshold {ThresholdMs} ms)",
                    typeof(TRequest).Name,
                    stopwatch.ElapsedMilliseconds,
                    SlowRequestThresholdMs);
            }
        }
    }
}