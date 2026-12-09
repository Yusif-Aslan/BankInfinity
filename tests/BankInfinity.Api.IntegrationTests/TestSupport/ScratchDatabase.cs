// tests/BankInfinity.Api.IntegrationTests/TestSupport/ScratchDatabase.cs
using BankInfinity.Infrastructure.Persistence;
using BankInfinity.Infrastructure.Persistence.Initialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Quartz;

namespace BankInfinity.Api.IntegrationTests.TestSupport;

/// <summary>
/// A database of its own in the shared container, for tests that need an empty or freshly
/// migrated schema, plus hosts of the Api that use it instead of the shared database.
/// </summary>
internal sealed class ScratchDatabase : IAsyncDisposable
{
    private readonly IntegrationTestFixture _fixture;
    private readonly string _databaseName;

    private ScratchDatabase(IntegrationTestFixture fixture, string databaseName)
    {
        _fixture = fixture;
        _databaseName = databaseName;
        ConnectionString = new NpgsqlConnectionStringBuilder(fixture.PostgresConnectionString) { Database = databaseName }.ConnectionString;
        SchedulerName = $"scheduler-{databaseName}";
    }

    public string ConnectionString { get; }

    /// <summary>Quartz keeps schedulers in a process-wide registry by name; a name of its own keeps this host's scheduler apart.</summary>
    public string SchedulerName { get; }

    public static async Task<ScratchDatabase> CreateAsync(IntegrationTestFixture fixture, bool migrate)
    {
        var databaseName = $"scratch_{Guid.NewGuid():N}";

        await ExecuteAsync(fixture.PostgresConnectionString, $"""CREATE DATABASE "{databaseName}" """, TestContext.Current.CancellationToken);

        var database = new ScratchDatabase(fixture, databaseName);

        if (migrate)
            await database.MigrateAsync();

        return database;
    }

    public async Task MigrateAsync()
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync(TestContext.Current.CancellationToken);
    }

    public BankInfinityDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<BankInfinityDbContext>().UseNpgsql(ConnectionString).Options);

    /// <summary>
    /// A host whose database, scheduler store and startup policy point here. The RabbitMQ
    /// consumers and the outbox relay are left out: they would compete with the shared host for
    /// its messages and record them in this database.
    /// </summary>
    public WebApplicationFactory<Program> CreateHost(
        IReadOnlyDictionary<string, string?>? settings = null,
        Action<IServiceCollection>? configureServices = null) =>
        _fixture.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(settings ?? new Dictionary<string, string?>()));

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<NpgsqlDataSource>();
                services.AddSingleton(_ => new NpgsqlDataSourceBuilder(ConnectionString).Build());

                services.RemoveAll<DatabaseReadinessPolicy>();
                services.AddSingleton(new DatabaseReadinessPolicy(TimeSpan.FromMilliseconds(200), TimeSpan.FromMinutes(2)));

                services.PostConfigure<QuartzOptions>(options =>
                {
                    foreach (var key in options.Keys.Where(k => k.EndsWith(".connectionString", StringComparison.Ordinal)).ToList())
                        options[key] = ConnectionString;

                    options["quartz.scheduler.instanceName"] = SchedulerName;
                });

                var messaging = services
                    .Where(d => d.ServiceType == typeof(IHostedService)
                        && d.ImplementationType?.Namespace?.StartsWith("BankInfinity.Infrastructure.Messaging", StringComparison.Ordinal) == true)
                    .ToList();

                foreach (var descriptor in messaging)
                    services.Remove(descriptor);

                configureServices?.Invoke(services);
            });
        });

    public async ValueTask DisposeAsync()
    {
        await ExecuteAsync(_fixture.PostgresConnectionString, $"""DROP DATABASE IF EXISTS "{_databaseName}" WITH (FORCE)""", CancellationToken.None);
    }

    private static async Task ExecuteAsync(string connectionString, string sql, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
