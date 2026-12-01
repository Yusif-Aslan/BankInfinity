// tests/BankInfinity.Api.IntegrationTests/DailyInterestAccrualTests.cs
using BankInfinity.Api.IntegrationTests.TestSupport;
using BankInfinity.Application.Features.Interest.Commands.AccrueDailyInterest;
using BankInfinity.Domain.Enums;
using BankInfinity.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace BankInfinity.Api.IntegrationTests;

/// <summary>
/// Runs the accrual command against the real database. The database is shared with the rest of
/// the collection, so every assertion is scoped to the accounts the test seeded itself.
/// </summary>
[Collection(nameof(IntegrationTestCollection))]
public class DailyInterestAccrualTests(IntegrationTestFixture fixture)
{
    // 1000 * 0.365 / 365 = exactly 1.00 per day.
    private const decimal SeedBalance = 1000m;
    private const decimal InterestRate = 0.365m;

    [Fact]
    public async Task Accrual_MoreDueAccountsThanOneBatch_CreditsEveryAccountOnceAndSecondRunCreditsNone()
    {
        var auth = await fixture.CreateAuthenticatedClientAsync($"interest-{Guid.NewGuid():N}@example.com", "Password123!");
        var accountIds = await AccountSeeding.SeedSavingsAccountsAsync(fixture, auth.UserId, 250, SeedBalance, InterestRate);

        await RunAccrualAsync();

        var afterFirstRun = await LoadAccrualStateAsync(accountIds);

        afterFirstRun.Should().HaveCount(250);
        afterFirstRun.Should().OnlyContain(s => s.InterestEntries == 1 && s.Balance == 1001m);

        await RunAccrualAsync();

        var afterSecondRun = await LoadAccrualStateAsync(accountIds);

        afterSecondRun.Should().OnlyContain(s => s.InterestEntries == 1 && s.Balance == 1001m);
    }

    [Fact]
    public async Task Accrual_AccountRowLockedByConcurrentTransaction_WaitsForLockThenAccruesOnCommittedBalance()
    {
        var auth = await fixture.CreateAuthenticatedClientAsync($"interest-lock-{Guid.NewGuid():N}@example.com", "Password123!");
        var accountIds = await AccountSeeding.SeedSavingsAccountsAsync(fixture, auth.UserId, 3, SeedBalance, InterestRate);
        var lockedAccountId = accountIds[1];

        await using var holder = new NpgsqlConnection(fixture.PostgresConnectionString);
        await holder.OpenAsync(TestContext.Current.CancellationToken);
        await using var holderTransaction = await holder.BeginTransactionAsync(TestContext.Current.CancellationToken);

        var holderPid = await ExecuteScalarAsync<int>(holder, holderTransaction, "SELECT pg_backend_pid()");

        await ExecuteNonQueryAsync(
            holder,
            holderTransaction,
            """SELECT 1 FROM "Accounts" WHERE "Id" = @id FOR UPDATE""",
            lockedAccountId);

        // Stands in for a concurrent transfer that has locked the row and changed its balance
        // but not committed yet.
        await ExecuteNonQueryAsync(
            holder,
            holderTransaction,
            """UPDATE "Accounts" SET "Balance" = 2000 WHERE "Id" = @id""",
            lockedAccountId);

        var logger = new CapturingLogger<AccrueDailyInterestCommandHandler>();
        var accrual = RunAccrualHandlerAsync(logger);

        await WaitUntilBlockedByAsync(holderPid, TimeSpan.FromSeconds(30));
        accrual.IsCompleted.Should().BeFalse("the job must be waiting on the held row lock");

        await holderTransaction.CommitAsync(TestContext.Current.CancellationToken);
        await accrual.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        logger.Entries.Should().NotContain(
            e => e.Level >= LogLevel.Warning,
            "no page may fail and be retried — the job has to wait for the lock, not error out");

        var state = await LoadAccrualStateAsync(accountIds);

        state.Should().HaveCount(3);
        state.Should().OnlyContain(s => s.InterestEntries == 1);
        // 2000 * 0.365 / 365 = 2.00 — interest on the balance committed while the job waited.
        state.Single(s => s.AccountId == lockedAccountId).Balance.Should().Be(2002m);
        state.Where(s => s.AccountId != lockedAccountId).Should().OnlyContain(s => s.Balance == 1001m);

        var lockedBalanceAfter = await LoadInterestBalanceAfterAsync(lockedAccountId);
        lockedBalanceAfter.Should().Be(2002m);
    }

    private async Task RunAccrualHandlerAsync(CapturingLogger<AccrueDailyInterestCommandHandler> logger)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var handler = ActivatorUtilities.CreateInstance<AccrueDailyInterestCommandHandler>(scope.ServiceProvider, logger);

        var result = await handler.Handle(new AccrueDailyInterestCommand(), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
    }

    private async Task WaitUntilBlockedByAsync(int holderPid, TimeSpan timeout)
    {
        await using var probe = new NpgsqlConnection(fixture.PostgresConnectionString);
        await probe.OpenAsync(TestContext.Current.CancellationToken);

        var deadline = DateTime.UtcNow + timeout;

        while (DateTime.UtcNow < deadline)
        {
            await using var command = new NpgsqlCommand(
                "SELECT count(*) FROM pg_stat_activity WHERE @holderPid = ANY(pg_blocking_pids(pid))",
                probe);
            command.Parameters.AddWithValue("holderPid", holderPid);

            var blockedSessions = (long)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;

            if (blockedSessions > 0)
                return;

            await Task.Delay(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("The accrual job never blocked on the held row lock.");
    }

    private static async Task<T> ExecuteScalarAsync<T>(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        return (T)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }

    private static async Task ExecuteNonQueryAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql, Guid accountId)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.AddWithValue("id", accountId);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private async Task<decimal> LoadInterestBalanceAfterAsync(Guid accountId)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();

        return await dbContext.Transactions
            .AsNoTracking()
            .Where(t => t.AccountId == accountId && t.Type == TransactionType.InterestAccrual)
            .Select(t => t.BalanceAfter.Amount)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task RunAccrualAsync()
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var result = await sender.Send(new AccrueDailyInterestCommand(), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
    }

    private async Task<IReadOnlyList<AccrualState>> LoadAccrualStateAsync(IReadOnlyList<Guid> accountIds)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();

        var balances = await dbContext.Accounts
            .AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .Select(a => new { a.Id, a.Balance.Amount })
            .ToListAsync(TestContext.Current.CancellationToken);

        var interestEntries = await dbContext.Transactions
            .AsNoTracking()
            .Where(t => accountIds.Contains(t.AccountId) && t.Type == TransactionType.InterestAccrual)
            .GroupBy(t => t.AccountId)
            .Select(g => new { AccountId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.AccountId, x => x.Count, TestContext.Current.CancellationToken);

        return balances
            .Select(b => new AccrualState(b.Id, b.Amount, interestEntries.GetValueOrDefault(b.Id)))
            .ToList();
    }

    private sealed record AccrualState(Guid AccountId, decimal Balance, int InterestEntries);
}
