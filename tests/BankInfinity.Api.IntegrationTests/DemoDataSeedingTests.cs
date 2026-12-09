// tests/BankInfinity.Api.IntegrationTests/DemoDataSeedingTests.cs
using System.Net;
using System.Net.Http.Json;
using BankInfinity.Api.IntegrationTests.TestSupport;
using BankInfinity.Domain.Enums;
using BankInfinity.Infrastructure.Persistence;
using BankInfinity.Infrastructure.Persistence.Initialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BankInfinity.Api.IntegrationTests;

[Collection(nameof(IntegrationTestCollection))]
public class DemoDataSeedingTests(IntegrationTestFixture fixture)
{
    private const string DemoPassword = "Demo-Passw0rd-1";

    private static readonly TimeSpan InitializationTimeout = TimeSpan.FromMinutes(1);

    private static readonly Dictionary<string, string?> DemoSettings = new()
    {
        ["DemoData:Enabled"] = "true",
        ["DemoData:Password"] = DemoPassword
    };

    [Fact]
    public async Task Seeding_TwiceProducesTheSameRows_ConsistentLedgersAndNoOutboxMessages()
    {
        await using var database = await ScratchDatabase.CreateAsync(fixture, migrate: true);

        await RunHostAsync(database);
        var afterFirstRun = await CountRowsAsync(database);

        await RunHostAsync(database);
        var afterSecondRun = await CountRowsAsync(database);

        afterSecondRun.Should().Be(afterFirstRun);
        afterFirstRun.Should().Be(new RowCounts(Users: 3, Accounts: 4, Transactions: 46, Cards: 1, CardAuditEvents: 1, OutboxMessages: 0));

        await using var dbContext = database.CreateDbContext();
        var cancellationToken = TestContext.Current.CancellationToken;

        var accounts = await dbContext.Accounts.AsNoTracking().ToListAsync(cancellationToken);
        var entries = await dbContext.Transactions.AsNoTracking().ToListAsync(cancellationToken);

        foreach (var account in accounts)
        {
            var ledger = entries
                .Where(t => t.AccountId == account.Id)
                .OrderBy(t => t.CreatedAtUtc)
                .ThenBy(t => t.Id)
                .ToList();

            var running = 0m;

            foreach (var entry in ledger)
            {
                running += IsCredit(entry.Type) ? entry.Amount.Amount : -entry.Amount.Amount;
                entry.BalanceAfter.Amount.Should().Be(running, $"entry {entry.Id} must carry the running balance");
            }

            account.Balance.Amount.Should().Be(running, $"account {account.Id} must equal the sum of its ledger");
        }
    }

    [Fact]
    public async Task Seeding_CreatesTheDemoCustomersWithTheirBalancesAndHistory()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await using var database = await ScratchDatabase.CreateAsync(fixture, migrate: true);
        var seededAt = DateTime.UtcNow;
        await using var host = await RunHostAsync(database, keepRunning: true);

        await using var dbContext = database.CreateDbContext();

        var anna = await dbContext.Users.AsNoTracking().SingleAsync(u => u.Email.Value == DemoDataCatalog.Anna.Email, cancellationToken);
        var piotr = await dbContext.Users.AsNoTracking().SingleAsync(u => u.Email.Value == DemoDataCatalog.Piotr.Email, cancellationToken);
        var ewa = await dbContext.Users.AsNoTracking().SingleAsync(u => u.Email.Value == DemoDataCatalog.Ewa.Email, cancellationToken);

        anna.Status.Should().Be(UserStatus.Active);
        piotr.Status.Should().Be(UserStatus.Active);
        ewa.Status.Should().Be(UserStatus.PendingKyc);
        new[] { anna, piotr, ewa }.Should().OnlyContain(u => u.Role == UserRole.Customer);

        var balances = (await dbContext.Accounts.AsNoTracking().ToListAsync(cancellationToken))
            .Select(a => (a.UserId, a.Type, a.Balance.Currency, a.Balance.Amount, a.InterestRate, a.Status))
            .ToList();

        balances.Should().BeEquivalentTo(new[]
        {
            (anna.Id, AccountType.Checking, Currency.Pln, 12_450.00m, 0m, AccountStatus.Active),
            (anna.Id, AccountType.Savings, Currency.Pln, 30_000.00m, 0.02m, AccountStatus.Active),
            (anna.Id, AccountType.Checking, Currency.Eur, 1_200.00m, 0m, AccountStatus.Active),
            (piotr.Id, AccountType.Checking, Currency.Pln, 3_200.00m, 0m, AccountStatus.Active)
        });

        var annaAccountIds = await dbContext.Accounts.Where(a => a.UserId == anna.Id).Select(a => a.Id).ToListAsync(cancellationToken);
        var annaEntries = await dbContext.Transactions
            .AsNoTracking()
            .Where(t => annaAccountIds.Contains(t.AccountId))
            .ToListAsync(cancellationToken);

        annaEntries.Should().HaveCount(DemoDataCatalog.AnnaLedger.Count);
        annaEntries.Should().OnlyContain(t => t.CreatedAtUtc >= seededAt.Date.AddDays(-DemoDataCatalog.HistoryDays) && t.CreatedAtUtc < seededAt);
        annaEntries.Should().OnlyContain(t => t.CreatedAtUtc == t.UpdatedAtUtc);

        var cardPayments = annaEntries.Where(t => t.Type == TransactionType.CardPurchase).ToList();
        cardPayments.Should().NotBeEmpty();
        cardPayments.Should().OnlyContain(t => t.CardId != null && t.Category != ExpenseCategory.Uncategorized);
        cardPayments.Select(t => t.Category).Distinct().Should().HaveCountGreaterThan(5);

        annaEntries.Where(t => t.Type == TransactionType.Deposit && t.Category == ExpenseCategory.Salary).Should().HaveCount(2);

        var transferLegs = await dbContext.Transactions
            .AsNoTracking()
            .Where(t => t.TransferGroupId != null)
            .ToListAsync(cancellationToken);

        transferLegs.GroupBy(t => t.TransferGroupId).Should().HaveCount(5).And.OnlyContain(group =>
            group.Count() == 2
            && group.Count(t => t.Type == TransactionType.TransferOut) == 1
            && group.Count(t => t.Type == TransactionType.TransferIn) == 1
            && group.Select(t => t.CreatedAtUtc).Distinct().Count() == 1);

        var card = await dbContext.Cards.AsNoTracking().SingleAsync(cancellationToken);
        card.UserId.Should().Be(anna.Id);
        card.Status.Should().Be(CardStatus.Active);
        card.CreatedAtUtc.Should().BeBefore(annaEntries.Where(t => t.CardId != null).Min(t => t.CreatedAtUtc));

        (await dbContext.Accounts.CountAsync(a => a.UserId == ewa.Id, cancellationToken)).Should().Be(0);

        using var client = host.CreateClient();
        using var login = await LoginAsync(client, DemoDataCatalog.Anna.Email, DemoPassword);
        login.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public void Seeder_IsNotRegistered_WhenDemoDataIsDisabled()
    {
        using (var scope = fixture.Services.CreateScope())
            scope.ServiceProvider.GetService<DemoDataSeeder>().Should().BeNull();

        RegistersSeeder(enabled: "false").Should().BeFalse();
        RegistersSeeder(enabled: null).Should().BeFalse();
        RegistersSeeder(enabled: "true").Should().BeTrue();
    }

    private static bool RegistersSeeder(string? enabled)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["DemoData:Enabled"] = enabled })
            .Build();

        var services = new ServiceCollection();
        services.AddDatabaseInitialization(configuration);

        return services.Any(d => d.ServiceType == typeof(DemoDataSeeder));
    }

    /// <summary>
    /// DemoData:Enabled is read while services are registered, before a test host's own
    /// configuration is applied, so the host registers the seeder through the same extension.
    /// </summary>
    private static async Task<WebApplicationFactory<Program>> RunHostAsync(ScratchDatabase database, bool keepRunning = false)
    {
        var demoConfiguration = new ConfigurationBuilder().AddInMemoryCollection(DemoSettings).Build();
        var host = database.CreateHost(DemoSettings, services => services.AddDemoDataSeeding(demoConfiguration));

        var status = await host.Services
            .GetRequiredService<DatabaseInitializationState>()
            .WhenFinished
            .WaitAsync(InitializationTimeout, TestContext.Current.CancellationToken);

        status.Should().Be(DatabaseInitializationStatus.Completed);

        if (!keepRunning)
            await host.DisposeAsync();

        return host;
    }

    private static async Task<RowCounts> CountRowsAsync(ScratchDatabase database)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var dbContext = database.CreateDbContext();

        return new RowCounts(
            await dbContext.Users.CountAsync(cancellationToken),
            await dbContext.Accounts.CountAsync(cancellationToken),
            await dbContext.Transactions.CountAsync(cancellationToken),
            await dbContext.Cards.CountAsync(cancellationToken),
            await dbContext.CardAuditEvents.CountAsync(cancellationToken),
            await dbContext.OutboxMessages.CountAsync(cancellationToken));
    }

    private static bool IsCredit(TransactionType type) =>
        type is TransactionType.Deposit or TransactionType.TransferIn or TransactionType.InterestAccrual;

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

    private sealed record RowCounts(int Users, int Accounts, int Transactions, int Cards, int CardAuditEvents, int OutboxMessages);
}
