// src/BankInfinity.Infrastructure/Persistence/IdempotencyKeyStore.cs
using BankInfinity.Application.Common.Interfaces.Persistence;
using Npgsql;

namespace BankInfinity.Infrastructure.Persistence;

/// <summary>
/// Every method opens its own connection from the shared <see cref="NpgsqlDataSource"/> and
/// commits immediately — independent of any ambient EF Core transaction. If a claim shared
/// the caller's transaction it would roll back alongside a failed command, and two concurrent
/// retries could both believe they'd claimed the key.
/// </summary>
public sealed class IdempotencyKeyStore(NpgsqlDataSource dataSource) : IIdempotencyKeyStore
{
    public async Task<IdempotencyClaim> TryClaimAsync(
        string key,
        Guid? userId,
        string requestHash,
        string requestName,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        await using (var insertCommand = connection.CreateCommand())
        {
            insertCommand.CommandText = """
                INSERT INTO "IdempotencyKeys" ("Key", "UserId", "RequestHash", "RequestName", "Status", "CreatedAtUtc", "ExpiresAtUtc")
                VALUES (@key, @userId, @requestHash, @requestName, 'Claimed', @createdAtUtc, @expiresAtUtc)
                ON CONFLICT ("Key") DO NOTHING
                """;

            insertCommand.Parameters.AddWithValue("key", key);
            insertCommand.Parameters.AddWithValue("userId", (object?)userId ?? DBNull.Value);
            insertCommand.Parameters.AddWithValue("requestHash", requestHash);
            insertCommand.Parameters.AddWithValue("requestName", requestName);
            insertCommand.Parameters.AddWithValue("createdAtUtc", DateTime.UtcNow);
            insertCommand.Parameters.AddWithValue("expiresAtUtc", expiresAtUtc);

            var inserted = await insertCommand.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

            if (inserted == 1)
                return new IdempotencyClaim(IdempotencyClaimStatus.Claimed, null);
        }

        await using var selectCommand = connection.CreateCommand();

        selectCommand.CommandText = """
            SELECT "RequestHash", "Status", "CachedResponsePayload" FROM "IdempotencyKeys" WHERE "Key" = @key
            """;

        selectCommand.Parameters.AddWithValue("key", key);

        await using var reader = await selectCommand.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);

        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            // Vanishingly unlikely race with a concurrent purge — force the client to retry.
            return new IdempotencyClaim(IdempotencyClaimStatus.InFlight, null);
        }

        var existingHash = reader.GetString(0);
        var status = reader.GetString(1);
        var cachedPayload = reader.IsDBNull(2) ? null : reader.GetString(2);

        if (existingHash != requestHash)
            return new IdempotencyClaim(IdempotencyClaimStatus.PayloadMismatch, null);

        return status == "Completed"
            ? new IdempotencyClaim(IdempotencyClaimStatus.AlreadyCompleted, cachedPayload)
            : new IdempotencyClaim(IdempotencyClaimStatus.InFlight, null);
    }

    public async Task CompleteAsync(string key, string responsePayload, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();

        command.CommandText = """
            UPDATE "IdempotencyKeys" SET "Status" = 'Completed', "CachedResponsePayload" = @payload WHERE "Key" = @key
            """;

        command.Parameters.AddWithValue("payload", responsePayload);
        command.Parameters.AddWithValue("key", key);

        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task ReleaseAsync(string key, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();

        command.CommandText = """DELETE FROM "IdempotencyKeys" WHERE "Key" = @key""";
        command.Parameters.AddWithValue("key", key);

        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<int> PurgeExpiredAsync(DateTime asOfUtc, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();

        command.CommandText = """DELETE FROM "IdempotencyKeys" WHERE "ExpiresAtUtc" < @asOfUtc""";
        command.Parameters.AddWithValue("asOfUtc", asOfUtc);

        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }
}
