// src/BankInfinity.Application/Common/Interfaces/Persistence/IIdempotencyKeyStore.cs
namespace BankInfinity.Application.Common.Interfaces.Persistence;

public enum IdempotencyClaimStatus
{
    /// <summary>First time this key was seen — the caller owns it and should execute the handler.</summary>
    Claimed = 0,

    /// <summary>Key exists, payload hash matches, handler already completed — replay the cached response.</summary>
    AlreadyCompleted = 1,

    /// <summary>Key exists, payload hash matches, but the original request is still running → 409.</summary>
    InFlight = 2,

    /// <summary>Key reused with a different payload → 409 (decision 2b-A).</summary>
    PayloadMismatch = 3
}

public sealed record IdempotencyClaim(IdempotencyClaimStatus Status, string? CachedResponsePayload);

/// <summary>
/// Postgres-backed idempotency ledger (decision 2a-A — no Redis).
///
/// CRITICAL CONTRACT: every method here MUST run on its own connection and commit
/// immediately, independently of any ambient transaction. If the claim shared the
/// caller's transaction it would roll back alongside a failed transfer, and two
/// concurrent retries could both believe they claimed the key.
///
/// The claim itself must be atomic — implement via
/// <c>INSERT … ON CONFLICT (Key) DO NOTHING</c> and inspect the affected row count.
/// </summary>
public interface IIdempotencyKeyStore
{
    Task<IdempotencyClaim> TryClaimAsync(
        string key,
        Guid? userId,
        string requestHash,
        string requestName,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken = default);

    /// <summary>Marks the claim completed and stores the serialized response for replay.</summary>
    Task CompleteAsync(string key, string responsePayload, CancellationToken cancellationToken = default);

    /// <summary>
    /// Releases a claim so the client can retry with the same key. Called when the
    /// handler failed — failures are deliberately not cached, otherwise a transient
    /// error would be permanently replayed to the client.
    /// </summary>
    Task ReleaseAsync(string key, CancellationToken cancellationToken = default);

    Task<int> PurgeExpiredAsync(DateTime asOfUtc, CancellationToken cancellationToken = default);
}