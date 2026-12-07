// tests/BankInfinity.Api.IntegrationTests/AccountOpenUniqueIndexMigrationTests.cs
using System.Security.Cryptography;
using BankInfinity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace BankInfinity.Api.IntegrationTests;

/// <summary>
/// Runs AddAccountOpenUniqueIndex against data written under the previous schema, in a database
/// of its own so the shared, already-migrated one is never rolled back.
/// </summary>
[Collection(nameof(IntegrationTestCollection))]
public class AccountOpenUniqueIndexMigrationTests(IntegrationTestFixture fixture)
{
    private const string PreviousMigration = "20261119220734_AdminUserSearchIndexes";
    private const string IndexName = "IX_Accounts_UserId_Type_Currency_Open";

    [Fact]
    public async Task Migrate_FundedDuplicateBlocksMigration_EmptyDuplicatesAreClosedOnceResolved()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var databaseName = $"migration_{Guid.NewGuid():N}";

        await ExecuteAsync(fixture.PostgresConnectionString, $"""CREATE DATABASE "{databaseName}" """, cancellationToken);

        try
        {
            var connectionString = new NpgsqlConnectionStringBuilder(fixture.PostgresConnectionString) { Database = databaseName }.ConnectionString;

            await MigrateAsync(connectionString, PreviousMigration, cancellationToken);

            var createdAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var emptyGroupOwner = Guid.CreateVersion7();
            var fundedGroupOwner = Guid.CreateVersion7();

            var oldestEmpty = await InsertAccountAsync(connectionString, emptyGroupOwner, "Checking", "Usd", 0m, createdAt, cancellationToken);
            var youngerEmpty = await InsertAccountAsync(connectionString, emptyGroupOwner, "Checking", "Usd", 0m, createdAt.AddHours(1), cancellationToken);
            var oldestOfFundedGroup = await InsertAccountAsync(connectionString, fundedGroupOwner, "Savings", "Eur", 0m, createdAt, cancellationToken);
            var fundedDuplicate = await InsertAccountAsync(connectionString, fundedGroupOwner, "Savings", "Eur", 25m, createdAt.AddHours(1), cancellationToken);

            var blockedMigration = () => MigrateAsync(connectionString, null, cancellationToken);

            (await blockedMigration.Should().ThrowAsync<PostgresException>())
                .Which.Should().Match<PostgresException>(e => e.SqlState == "P0001" && e.MessageText.Contains(fundedDuplicate.ToString()));

            // The failed migration rolled back as a whole: nothing was closed and no index exists.
            (await GetStatusAsync(connectionString, youngerEmpty, cancellationToken)).Should().Be("Active");
            (await IndexExistsAsync(connectionString, cancellationToken)).Should().BeFalse();

            await ExecuteAsync(connectionString, $"""DELETE FROM "Accounts" WHERE "Id" = '{fundedDuplicate}'""", cancellationToken);

            await MigrateAsync(connectionString, null, cancellationToken);

            (await GetStatusAsync(connectionString, oldestEmpty, cancellationToken)).Should().Be("Active");
            (await GetStatusAsync(connectionString, youngerEmpty, cancellationToken)).Should().Be("Closed");
            (await GetStatusAsync(connectionString, oldestOfFundedGroup, cancellationToken)).Should().Be("Active");
            (await IndexExistsAsync(connectionString, cancellationToken)).Should().BeTrue();
        }
        finally
        {
            await ExecuteAsync(fixture.PostgresConnectionString, $"""DROP DATABASE IF EXISTS "{databaseName}" WITH (FORCE)""", CancellationToken.None);
        }
    }

    private static async Task MigrateAsync(string connectionString, string? targetMigration, CancellationToken cancellationToken)
    {
        var options = new DbContextOptionsBuilder<BankInfinityDbContext>().UseNpgsql(connectionString).Options;

        await using var context = new BankInfinityDbContext(options);
        await context.GetService<IMigrator>().MigrateAsync(targetMigration, cancellationToken);
    }

    private static async Task<Guid> InsertAccountAsync(
        string connectionString,
        Guid userId,
        string type,
        string currency,
        decimal balance,
        DateTime createdAtUtc,
        CancellationToken cancellationToken)
    {
        var id = Guid.CreateVersion7();

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new NpgsqlCommand(
            """
            INSERT INTO "Accounts" ("Id", "UserId", "AccountNumber", "Type", "Status", "OverdraftLimit", "InterestRate", "Balance", "Currency", "CreatedAtUtc", "UpdatedAtUtc")
            VALUES (@id, @userId, @accountNumber, @type, 'Active', 0, 0, @balance, @currency, @createdAtUtc, @createdAtUtc)
            """,
            connection);

        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("userId", userId);
        command.Parameters.AddWithValue("accountNumber", LegacyAccountNumber());
        command.Parameters.AddWithValue("type", type);
        command.Parameters.AddWithValue("balance", balance);
        command.Parameters.AddWithValue("currency", currency);
        command.Parameters.AddWithValue("createdAtUtc", createdAtUtc);

        await command.ExecuteNonQueryAsync(cancellationToken);

        return id;
    }

    // The schema this test starts from stores an 11-character "BI" number; only uniqueness matters here.
    private static string LegacyAccountNumber() =>
        $"BI{RandomNumberGenerator.GetInt32(1_000_000_000):D9}";

    private static async Task<string> GetStatusAsync(string connectionString, Guid accountId, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new NpgsqlCommand("""SELECT "Status" FROM "Accounts" WHERE "Id" = @id""", connection);
        command.Parameters.AddWithValue("id", accountId);

        return (string)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    private static async Task<bool> IndexExistsAsync(string connectionString, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new NpgsqlCommand(
            "SELECT EXISTS (SELECT 1 FROM pg_indexes WHERE tablename = 'Accounts' AND indexname = @indexName)",
            connection);
        command.Parameters.AddWithValue("indexName", IndexName);

        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    private static async Task ExecuteAsync(string connectionString, string sql, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
