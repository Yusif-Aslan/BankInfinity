// tests/BankInfinity.Api.IntegrationTests/AccountIbanBackfillMigrationTests.cs
using System.Security.Cryptography;
using BankInfinity.Domain.Common;
using BankInfinity.Domain.ValueObjects;
using BankInfinity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace BankInfinity.Api.IntegrationTests;

/// <summary>
/// Runs ReplaceAccountNumberWithIban against accounts written under the previous schema, in a
/// database of its own so the shared, already-migrated one is never rolled back.
/// </summary>
[Collection(nameof(IntegrationTestCollection))]
public class AccountIbanBackfillMigrationTests(IntegrationTestFixture fixture)
{
    private const string PreviousMigration = "20261201120459_AddLoginLockoutAndTermsAcceptance";
    private const string IbanMigration = "20261207155111_ReplaceAccountNumberWithIban";
    private const int SeededAccountCount = 250;

    [Fact]
    public async Task Up_BackfillsEveryExistingAccountWithAValidUniqueIbanAndDropsAccountNumber()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await WithScratchDatabaseAsync(async connectionString =>
        {
            await MigrateAsync(connectionString, PreviousMigration, cancellationToken);
            var seededIds = await SeedLegacyAccountsAsync(connectionString, cancellationToken);

            await MigrateAsync(connectionString, IbanMigration, cancellationToken);

            var ibans = await ReadColumnAsync(connectionString, "Iban", cancellationToken);

            ibans.Keys.Should().BeEquivalentTo(seededIds);
            ibans.Values.Should().OnlyHaveUniqueItems();
            ibans.Values.Should().AllSatisfy(value =>
            {
                Iban.TryParse(value, out var iban).Should().BeTrue($"'{value}' must be a valid IBAN");
                iban.Value.Should().Be(value, "the column stores the electronic format");
                iban.SortCode.Should().Be(BankIdentity.SortCode);
            });

            (await ColumnIsNullableAsync(connectionString, "Iban", cancellationToken)).Should().BeFalse();
            (await ColumnExistsAsync(connectionString, "AccountNumber", cancellationToken)).Should().BeFalse();
        });
    }

    [Fact]
    public async Task Down_RestoresAWellFormedUniqueAccountNumberForEveryAccount()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await WithScratchDatabaseAsync(async connectionString =>
        {
            await MigrateAsync(connectionString, PreviousMigration, cancellationToken);
            var seededIds = await SeedLegacyAccountsAsync(connectionString, cancellationToken);
            await MigrateAsync(connectionString, IbanMigration, cancellationToken);

            await MigrateAsync(connectionString, PreviousMigration, cancellationToken);

            var accountNumbers = await ReadColumnAsync(connectionString, "AccountNumber", cancellationToken);

            accountNumbers.Keys.Should().BeEquivalentTo(seededIds);
            accountNumbers.Values.Should().OnlyHaveUniqueItems();
            accountNumbers.Values.Should().AllSatisfy(value =>
            {
                value.Should().MatchRegex(@"^BI\d{9}$");
                HasValidLuhnCheckDigit(value[2..]).Should().BeTrue($"'{value}' must carry a Luhn check digit");
            });

            (await ColumnExistsAsync(connectionString, "Iban", cancellationToken)).Should().BeFalse();
        });
    }

    private async Task WithScratchDatabaseAsync(Func<string, Task> test)
    {
        var databaseName = $"migration_{Guid.NewGuid():N}";

        await ExecuteAsync(fixture.PostgresConnectionString, $"""CREATE DATABASE "{databaseName}" """, TestContext.Current.CancellationToken);

        try
        {
            await test(new NpgsqlConnectionStringBuilder(fixture.PostgresConnectionString) { Database = databaseName }.ConnectionString);
        }
        finally
        {
            await ExecuteAsync(fixture.PostgresConnectionString, $"""DROP DATABASE IF EXISTS "{databaseName}" WITH (FORCE)""", CancellationToken.None);
        }
    }

    private static async Task MigrateAsync(string connectionString, string targetMigration, CancellationToken cancellationToken)
    {
        var options = new DbContextOptionsBuilder<BankInfinityDbContext>().UseNpgsql(connectionString).Options;

        await using var context = new BankInfinityDbContext(options);
        await context.GetService<IMigrator>().MigrateAsync(targetMigration, cancellationToken);
    }

    private static async Task<IReadOnlyList<Guid>> SeedLegacyAccountsAsync(string connectionString, CancellationToken cancellationToken)
    {
        var createdAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var ids = new List<Guid>(SeededAccountCount);

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        for (var i = 0; i < SeededAccountCount; i++)
        {
            var id = Guid.CreateVersion7();

            // One owner per account: a user may hold only one open account per type and currency.
            await using var command = new NpgsqlCommand(
                """
                INSERT INTO "Accounts" ("Id", "UserId", "AccountNumber", "Type", "Status", "OverdraftLimit", "InterestRate", "Balance", "Currency", "CreatedAtUtc", "UpdatedAtUtc")
                VALUES (@id, @userId, @accountNumber, 'Checking', @status, 500, 0, @balance, 'Pln', @createdAtUtc, @createdAtUtc)
                """,
                connection);

            command.Parameters.AddWithValue("id", id);
            command.Parameters.AddWithValue("userId", Guid.CreateVersion7());
            command.Parameters.AddWithValue("accountNumber", $"BI{i:D9}");
            command.Parameters.AddWithValue("status", i % 5 == 0 ? "Closed" : "Active");
            command.Parameters.AddWithValue("balance", (decimal)RandomNumberGenerator.GetInt32(100_000) / 100);
            command.Parameters.AddWithValue("createdAtUtc", createdAt.AddMinutes(i));

            await command.ExecuteNonQueryAsync(cancellationToken);
            ids.Add(id);
        }

        return ids;
    }

    private static async Task<IReadOnlyDictionary<Guid, string>> ReadColumnAsync(string connectionString, string column, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new NpgsqlCommand($"""SELECT "Id", "{column}" FROM "Accounts" """, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var values = new Dictionary<Guid, string>();

        while (await reader.ReadAsync(cancellationToken))
            values[reader.GetGuid(0)] = reader.GetString(1);

        return values;
    }

    private static async Task<bool> ColumnExistsAsync(string connectionString, string column, CancellationToken cancellationToken) =>
        await QueryColumnAsync(connectionString, column, "count(*) > 0", cancellationToken);

    private static async Task<bool> ColumnIsNullableAsync(string connectionString, string column, CancellationToken cancellationToken) =>
        await QueryColumnAsync(connectionString, column, "bool_or(is_nullable = 'YES')", cancellationToken);

    private static async Task<bool> QueryColumnAsync(string connectionString, string column, string aggregate, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new NpgsqlCommand(
            $"SELECT coalesce({aggregate}, false) FROM information_schema.columns WHERE table_name = 'Accounts' AND column_name = @column",
            connection);
        command.Parameters.AddWithValue("column", column);

        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    private static async Task ExecuteAsync(string connectionString, string sql, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    // Payload digits followed by the check digit; the rightmost payload digit is doubled first.
    private static bool HasValidLuhnCheckDigit(string digitsWithCheckDigit)
    {
        var sum = 0;

        for (var i = 0; i < digitsWithCheckDigit.Length; i++)
        {
            var digit = digitsWithCheckDigit[^(i + 1)] - '0';

            if (i % 2 == 1)
            {
                digit *= 2;

                if (digit > 9)
                    digit -= 9;
            }

            sum += digit;
        }

        return sum % 10 == 0;
    }
}
