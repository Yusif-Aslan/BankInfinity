// src/BankInfinity.Application/Common/Extensions/ResultExtensions.cs
using BankInfinity.Application.Common.Models;

namespace BankInfinity.Application.Common.Extensions;

public static class ResultExtensions
{
    public static Result<TOut> Map<TIn, TOut>(this Result<TIn> result, Func<TIn, TOut> mapper) =>
        result.IsSuccess ? Result.Success(mapper(result.Value!)) : Result.Failure<TOut>(result.Error!);

    public static async Task<Result<TOut>> MapAsync<TIn, TOut>(
        this Task<Result<TIn>> resultTask,
        Func<TIn, TOut> mapper)
    {
        var result = await resultTask.ConfigureAwait(false);
        return result.Map(mapper);
    }

    public static Result<T> Ensure<T>(this Result<T> result, Func<T, bool> predicate, Error error) =>
        result.IsFailure || predicate(result.Value!) ? result : Result.Failure<T>(error);
}