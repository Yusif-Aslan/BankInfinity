// tests/BankInfinity.Api.IntegrationTests/DatabaseInitializationTests.cs
using System.Net;
using System.Net.Http.Json;
using BankInfinity.Api.IntegrationTests.TestSupport;
using BankInfinity.Application.Common.Constants;
using BankInfinity.Domain.Enums;
using BankInfinity.Infrastructure.Persistence.Initialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace BankInfinity.Api.IntegrationTests;

[Collection(nameof(IntegrationTestCollection))]
public class DatabaseInitializationTests(IntegrationTestFixture fixture)
{
    private const string AdminEmail = "operator@bankinfinity.example";
    private const string AdminPassword = "Operator-Passw0rd";

    private static readonly TimeSpan InitializationTimeout = TimeSpan.FromMinutes(1);

    private static readonly Dictionary<string, string?> AdminSettings = new()
    {
        ["Bootstrap:AdminEmail"] = AdminEmail,
        ["Bootstrap:AdminPassword"] = AdminPassword,
        ["Bootstrap:AdminFullName"] = "Bank Operator"
    };

    [Fact]
    public async Task Bootstrap_CreatesExactlyOneActiveAdministrator_AndASecondStartChangesNothing()
    {
        await using var database = await ScratchDatabase.CreateAsync(fixture, migrate: true);

        await using (var firstHost = database.CreateHost(AdminSettings))
        {
            (await WaitForInitializationAsync(firstHost)).Should().Be(DatabaseInitializationStatus.Completed);
        }

        var afterFirstStart = await ReadUsersAsync(database);

        afterFirstStart.Should().ContainSingle();
        var admin = afterFirstStart[0];
        admin.Email.Should().Be(AdminEmail);
        admin.FullName.Should().Be("Bank Operator");
        admin.Role.Should().Be(UserRole.Admin);
        admin.Status.Should().Be(UserStatus.Active);
        admin.TermsVersion.Should().Be(TermsOfService.CurrentVersion);
        admin.TermsAcceptedAtUtc.Should().NotBeNull();

        await using (var secondHost = database.CreateHost(AdminSettings))
        {
            (await WaitForInitializationAsync(secondHost)).Should().Be(DatabaseInitializationStatus.Completed);

            using var client = secondHost.CreateClient();
            using var login = await LoginAsync(client, AdminEmail, AdminPassword);
            login.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // The login above updates nothing for a user without failed attempts, so the row is untouched.
        (await ReadUsersAsync(database)).Should().BeEquivalentTo(afterFirstStart);
    }

    [Fact]
    public async Task Bootstrap_WithoutAdminEmail_CreatesNoUser()
    {
        await using var database = await ScratchDatabase.CreateAsync(fixture, migrate: true);
        await using var host = database.CreateHost();

        (await WaitForInitializationAsync(host)).Should().Be(DatabaseInitializationStatus.Completed);

        (await ReadUsersAsync(database)).Should().BeEmpty();
    }

    [Fact]
    public async Task EmptyDatabase_HostIsLiveButNotReadyAndSchedulerStopped_UntilMigrationsAreApplied()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await using var database = await ScratchDatabase.CreateAsync(fixture, migrate: false);
        await using var host = database.CreateHost(AdminSettings);
        using var client = host.CreateClient();

        var state = host.Services.GetRequiredService<DatabaseInitializationState>();

        using (var live = await client.GetAsync(new Uri("/health/live", UriKind.Relative), cancellationToken))
            live.StatusCode.Should().Be(HttpStatusCode.OK);

        // Several retry intervals pass without the schema appearing.
        var finishedEarly = await Task.WhenAny(state.WhenFinished, Task.Delay(TimeSpan.FromSeconds(2), cancellationToken));
        finishedEarly.Should().NotBeSameAs(state.WhenFinished);

        state.Status.Should().Be(DatabaseInitializationStatus.Pending);

        using (var ready = await client.GetAsync(new Uri("/health/ready", UriKind.Relative), cancellationToken))
            ready.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);

        await database.MigrateAsync();

        (await WaitForInitializationAsync(host)).Should().Be(DatabaseInitializationStatus.Completed);

        using (var ready = await client.GetAsync(new Uri("/health/ready", UriKind.Relative), cancellationToken))
            ready.StatusCode.Should().Be(HttpStatusCode.OK);

        (await ReadUsersAsync(database)).Should().ContainSingle(u => u.Email == AdminEmail && u.Role == UserRole.Admin);

        // A scheduler created before the migration would have failed its schema validation and
        // never started, so its check-in and its jobs in this database prove the start was held back.
        await WaitForSchedulerCheckInAsync(database);
        (await CountAsync(database, "SELECT count(*) FROM qrtz_job_details WHERE sched_name = @name")).Should().Be(3);
    }

    private static Task<DatabaseInitializationStatus> WaitForInitializationAsync(WebApplicationFactory<Program> host) =>
        host.Services.GetRequiredService<DatabaseInitializationState>().WhenFinished.WaitAsync(InitializationTimeout, TestContext.Current.CancellationToken);

    /// <summary>A clustered scheduler records its check-in when it starts, on its own hosted service.</summary>
    private static async Task WaitForSchedulerCheckInAsync(ScratchDatabase database)
    {
        var deadline = DateTime.UtcNow + InitializationTimeout;

        while (await CountAsync(database, "SELECT count(*) FROM qrtz_scheduler_state WHERE sched_name = @name") == 0)
        {
            if (DateTime.UtcNow >= deadline)
                throw new TimeoutException($"Scheduler {database.SchedulerName} did not start within {InitializationTimeout}.");

            await Task.Delay(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);
        }
    }

    private static async Task<long> CountAsync(ScratchDatabase database, string sql)
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("name", database.SchedulerName);

        return (long)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    private static async Task<List<UserRow>> ReadUsersAsync(ScratchDatabase database)
    {
        await using var dbContext = database.CreateDbContext();

        return await dbContext.Users
            .AsNoTracking()
            .Select(u => new UserRow(u.Id, u.Email.Value, u.FullName, u.Role, u.Status, u.TermsVersion, u.TermsAcceptedAtUtc, u.PasswordHash, u.UpdatedAtUtc))
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password)
    {
        var csrfToken = await IntegrationTestFixture.FetchCsrfTokenAsync(client);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { email, password })
        };
        request.Headers.Add("X-CSRF-TOKEN", csrfToken);

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private sealed record UserRow(
        Guid Id,
        string Email,
        string FullName,
        UserRole Role,
        UserStatus Status,
        string? TermsVersion,
        DateTime? TermsAcceptedAtUtc,
        string PasswordHash,
        DateTime UpdatedAtUtc);
}
