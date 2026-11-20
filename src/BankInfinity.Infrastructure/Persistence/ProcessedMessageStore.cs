// src/BankInfinity.Infrastructure/Persistence/ProcessedMessageStore.cs
using BankInfinity.Application.Common.Interfaces.Persistence;
using Npgsql;

namespace BankInfinity.Infrastructure.Persistence;

/// <summary>Inbox pattern — own connection per call, same reasoning as <see cref="IdempotencyKeyStore"/>.</summary>
public sealed class ProcessedMessageStore(NpgsqlDataSource dataSource) : IProcessedMessageStore
{
    public async Task<bool> TryMarkAsProcessedAsync(
        Guid messageId,
        string consumerName,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();

        command.CommandText = """
            INSERT INTO "ProcessedMessages" ("MessageId", "ConsumerName", "ProcessedAtUtc")
            VALUES (@messageId, @consumerName, @processedAtUtc)
            ON CONFLICT ("MessageId", "ConsumerName") DO NOTHING
            """;

        command.Parameters.AddWithValue("messageId", messageId);
        command.Parameters.AddWithValue("consumerName", consumerName);
        command.Parameters.AddWithValue("processedAtUtc", DateTime.UtcNow);

        var inserted = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

        return inserted == 1;
    }

    public async Task<int> PurgeOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();

        command.CommandText = """DELETE FROM "ProcessedMessages" WHERE "ProcessedAtUtc" < @cutoffUtc""";
        command.Parameters.AddWithValue("cutoffUtc", cutoffUtc);

        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }
}
