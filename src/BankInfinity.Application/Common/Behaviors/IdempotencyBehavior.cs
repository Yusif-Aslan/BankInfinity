// src/BankInfinity.Application/Common/Behaviors/IdempotencyBehavior.cs
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Models;
using MediatR;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Application.Common.Behaviors;

/// <summary>
/// Idempotency-Key enforcement for financial commands (decisions 2a-A / 2b-A).
///
/// Semantics:
///  • First request with a key → claim it, run the handler, cache the success payload.
///  • Retry with same key + same payload, original finished → replay the cached response.
///  • Retry with same key + same payload, original still running → 409 (in flight).
///  • Same key + different payload → 409 (payload mismatch).
///  • Handler failed → the claim is released so the client may legitimately retry.
/// </summary>
public sealed class IdempotencyBehavior<TRequest, TResponse>(
    IIdempotencyKeyStore idempotencyKeyStore,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<IdempotencyBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    private static readonly TimeSpan KeyRetention = TimeSpan.FromHours(24);

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (request is not IIdempotentCommand idempotentCommand)
            return await next(cancellationToken).ConfigureAwait(false);

        var key = idempotentCommand.IdempotencyKey;

        if (string.IsNullOrWhiteSpace(key))
        {
            return CreateFailure(Error.Validation(
                ErrorCodes.Idempotency.KeyMissing,
                "An Idempotency-Key header is required for this operation."));
        }

        var requestName = typeof(TRequest).Name;
        var requestHash = ComputeRequestHash(request);
        var expiresAtUtc = dateTimeProvider.UtcNow.Add(KeyRetention);

        var claim = await idempotencyKeyStore
            .TryClaimAsync(key, currentUser.UserId, requestHash, requestName, expiresAtUtc, cancellationToken)
            .ConfigureAwait(false);

        switch (claim.Status)
        {
            case IdempotencyClaimStatus.PayloadMismatch:
                logger.LogWarning(
                    "Idempotency key {IdempotencyKey} reused with a different payload for {RequestName}",
                    key,
                    requestName);

                return CreateFailure(Error.Conflict(
                    ErrorCodes.Idempotency.PayloadMismatch,
                    "This Idempotency-Key was already used with a different request payload."));

            case IdempotencyClaimStatus.InFlight:
                logger.LogInformation(
                    "Idempotency key {IdempotencyKey} is still in flight for {RequestName}",
                    key,
                    requestName);

                return CreateFailure(Error.Conflict(
                    ErrorCodes.Idempotency.RequestInFlight,
                    "The original request for this Idempotency-Key is still being processed. Retry shortly."));

            case IdempotencyClaimStatus.AlreadyCompleted:
                logger.LogInformation(
                    "Replaying cached response for idempotency key {IdempotencyKey}",
                    key);

                return DeserializeCachedResponse(claim.CachedResponsePayload);

            case IdempotencyClaimStatus.Claimed:
            default:
                break;
        }

        TResponse response;

        try
        {
            response = await next(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // Release before rethrowing: an unhandled exception must not leave a
            // permanently poisoned key that blocks every future retry.
            await idempotencyKeyStore.ReleaseAsync(key, CancellationToken.None).ConfigureAwait(false);
            throw;
        }

        if (response.IsFailure)
        {
            // Business failures are not cached — the client may fix the cause and retry.
            await idempotencyKeyStore.ReleaseAsync(key, CancellationToken.None).ConfigureAwait(false);
            return response;
        }

        var payload = JsonSerializer.Serialize(response, SerializerOptions);
        await idempotencyKeyStore.CompleteAsync(key, payload, cancellationToken).ConfigureAwait(false);

        return response;
    }

    private static string ComputeRequestHash(TRequest request)
    {
        // Records serialize in declaration order, so the hash is deterministic per type.
        var json = JsonSerializer.Serialize(request, SerializerOptions);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexStringLower(hash);
    }

    private TResponse DeserializeCachedResponse(string? payload)
    {
        if (string.IsNullOrWhiteSpace(payload))
        {
            return CreateFailure(Error.Failure(
                ErrorCodes.Idempotency.ReplayCorrupted,
                "The cached response for this Idempotency-Key could not be replayed."));
        }

        try
        {
            var deserialized = JsonSerializer.Deserialize<TResponse>(payload, SerializerOptions);

            return deserialized ?? CreateFailure(Error.Failure(
                ErrorCodes.Idempotency.ReplayCorrupted,
                "The cached response for this Idempotency-Key could not be replayed."));
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Failed to deserialize cached idempotent response for {RequestName}", typeof(TRequest).Name);

            return CreateFailure(Error.Failure(
                ErrorCodes.Idempotency.ReplayCorrupted,
                "The cached response for this Idempotency-Key could not be replayed."));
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