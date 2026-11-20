// src/BankInfinity.Application/Common/Models/Result.cs
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace BankInfinity.Application.Common.Models;

/// <summary>Non-generic result for commands that return no payload.</summary>
public class Result
{
    [JsonConstructor]
    public Result(bool isSuccess, Error? error)
    {
        if (isSuccess && error is not null && error != Error.None)
            throw new InvalidOperationException("A successful result cannot carry an error.");

        if (!isSuccess && (error is null || error == Error.None))
            throw new InvalidOperationException("A failed result must carry an error.");

        IsSuccess = isSuccess;
        Error = error;
    }

    public bool IsSuccess { get; }

    public bool IsFailure => !IsSuccess;

    public Error? Error { get; }

    public static Result Success() => new(true, null);

    public static Result Failure(Error error) => new(false, error);

    public static Result<TValue> Success<TValue>(TValue value) => new(true, value, null);

    public static Result<TValue> Failure<TValue>(Error error) => new(false, default, error);
}

public sealed class Result<TValue> : Result
{
    [JsonConstructor]
    public Result(bool isSuccess, TValue? value, Error? error) : base(isSuccess, error) => Value = value;

    public TValue? Value { get; }

    /// <summary>Guarded accessor — use after checking <see cref="Result.IsSuccess"/>.</summary>
    [JsonIgnore]
    [MemberNotNullWhen(true, nameof(Value))]
    public bool HasValue => IsSuccess && Value is not null;

    public static implicit operator Result<TValue>(TValue value) => Success(value);

    public static implicit operator Result<TValue>(Error error) => Failure<TValue>(error);

    public TOut Match<TOut>(Func<TValue, TOut> onSuccess, Func<Error, TOut> onFailure) =>
        IsSuccess ? onSuccess(Value!) : onFailure(Error!);
}