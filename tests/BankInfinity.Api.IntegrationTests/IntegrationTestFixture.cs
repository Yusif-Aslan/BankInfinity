// tests/BankInfinity.Api.IntegrationTests/IntegrationTestFixture.cs
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json.Serialization;
using BankInfinity.Api.IntegrationTests.TestSupport;
using BankInfinity.Application.Common.Constants;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Notifications;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.ValueObjects;
using BankInfinity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RabbitMQ.Client;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace BankInfinity.Api.IntegrationTests;

/// <summary>
/// Real Postgres + RabbitMQ via Testcontainers, with the actual Api host wired end to end
/// (WebApplicationFactory&lt;Program&gt;). Shared across a whole test collection so the
/// containers start once, not per test class.
/// </summary>
public sealed class IntegrationTestFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgresContainer = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("bankinfinity")
        .WithUsername("bankinfinity")
        .WithPassword("integration-test-password")
        .Build();

    // RabbitMQ's built-in "guest" user is restricted to true loopback connections by default;
    // a Testcontainers connection arrives via the mapped host port, which the broker sees as a
    // non-loopback peer and refuses ("ACCESS_REFUSED ... using authentication mechanism PLAIN").
    // A dedicated user sidesteps that restriction entirely.
    private const string RabbitMqUser = "bankinfinity";
    private const string RabbitMqPassword = "integration-test-password";

    // A fixed host port instead of a random one: Docker assigns a new random port when a stopped
    // container starts again, while the Api keeps the address it read at startup. OutboxTests stop
    // and restart the broker, so the address has to survive that.
    private static readonly int RabbitMqHostPort = GetFreeTcpPort();

    private readonly RabbitMqContainer _rabbitMqContainer = new RabbitMqBuilder("rabbitmq:4-management-alpine")
        .WithUsername(RabbitMqUser)
        .WithPassword(RabbitMqPassword)
        .WithPortBinding(RabbitMqHostPort, 5672)
        .Build();

    private static readonly string[] HighRateLimits =
    [
        "LoginPermitLimit",
        "RegisterPermitLimit",
        "ForgotPasswordPermitLimit",
        "ResetPasswordPermitLimit",
        "EmailVerificationPermitLimit",
        "LookupPermitLimit",
        "AssistantPermitLimit",
        "GlobalTokenLimit",
        "GlobalTokensPerPeriod"
    ];

    public HttpClient ApiClient { get; private set; } = null!;

    /// <summary>Replaces SMTP for the whole host, so consumer side effects can be asserted.</summary>
    public CapturingEmailSender EmailSender { get; } = new();

    public string PostgresConnectionString => _postgresContainer.GetConnectionString();

    /// <summary>Simulates a broker outage; the Api keeps running and reconnects after <see cref="StartRabbitMqAsync"/>.</summary>
    public Task StopRabbitMqAsync(CancellationToken cancellationToken = default) =>
        _rabbitMqContainer.StopAsync(cancellationToken);

    public Task StartRabbitMqAsync(CancellationToken cancellationToken = default) =>
        _rabbitMqContainer.StartAsync(cancellationToken);

    /// <summary>A fresh connection to the same RabbitMQ broker the Api under test is using — for
    /// tests that need to publish/inspect messages directly (e.g. DeadLetterQueueTests).</summary>
    public Task<IConnection> CreateRabbitMqConnectionAsync(CancellationToken cancellationToken = default)
    {
        var factory = new ConnectionFactory
        {
            HostName = _rabbitMqContainer.Hostname,
            Port = _rabbitMqContainer.GetMappedPublicPort(5672),
            UserName = RabbitMqUser,
            Password = RabbitMqPassword
        };

        return factory.CreateConnectionAsync(cancellationToken);
    }

    public async ValueTask InitializeAsync()
    {
        await _postgresContainer.StartAsync().ConfigureAwait(false);
        await _rabbitMqContainer.StartAsync().ConfigureAwait(false);

        // Environment variables, not ConfigureAppConfiguration. WebApplicationBuilder.CreateBuilder
        // in Program.cs reads environment variables as one of its very first configuration
        // sources — before any of Program.cs's own code runs. Several of our DI registration
        // extensions (AddPersistenceInfrastructure's NpgsqlDataSource, AddQuartzScheduling's
        // UsePostgres) read IConfiguration EAGERLY at registration time rather than deferring to
        // first use, so by the time WebApplicationFactory's ConfigureWebHost/ConfigureAppConfiguration
        // override would apply, that code has already run and captured the wrong (empty/default)
        // value — which is exactly what caused both the 28P01 auth failure (captured a stale
        // local-dev connection string) and the "Connection string not specified for DataSource:
        // default" Quartz failure (captured an empty one). Environment variables are set on this
        // process before WebApplicationFactory ever starts the host, so they're visible from the
        // very first configuration read, regardless of how eagerly each extension reads them.
        SetEnvironmentVariable("ConnectionStrings__Postgres", _postgresContainer.GetConnectionString());
        SetEnvironmentVariable("RabbitMq__HostName", _rabbitMqContainer.Hostname);
        SetEnvironmentVariable("RabbitMq__Port", _rabbitMqContainer.GetMappedPublicPort(5672).ToString(CultureInfo.InvariantCulture));
        SetEnvironmentVariable("RabbitMq__UserName", RabbitMqUser);
        SetEnvironmentVariable("RabbitMq__Password", RabbitMqPassword);
        // Not exercised by these tests, but required for IOptions ValidateOnStart.
        SetEnvironmentVariable("Jwt__SigningKey", "integration-test-signing-key-at-least-32-characters-long");
        SetEnvironmentVariable("Groq__ApiKey", "integration-test-key");
        SetEnvironmentVariable("Email__SmtpHost", "smtp.integration-test.local");
        SetEnvironmentVariable("Frontend__BaseUrl", "http://localhost:4200");

        // Fresh card key material per run, so no test depends on a committed key.
        SetEnvironmentVariable("Cards__ActivePanKeyId", "it1");
        SetEnvironmentVariable("Cards__PanEncryptionKeys__it1", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        SetEnvironmentVariable("Cards__PanHashKey", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        SetEnvironmentVariable("Cards__CvvKey", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));

        // Every test shares one host and, without forwarded headers, one client address — real
        // limits would throttle unrelated tests. RateLimitingTests lower a limit on their own host.
        foreach (var limit in HighRateLimits)
            SetEnvironmentVariable($"RateLimiting__{limit}", "100000");

        // A dedicated environment — never "Development" — guarantees appsettings.Development.json
        // (which points at a real local Postgres for day-to-day dev work, with its own hard-coded
        // credentials) is never merged in.
        SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Testing");

        // Apply migrations via a standalone DbContext, talking to the container directly and
        // completely independent of the Api's own DI container. This happens before the host is
        // created: accessing Services/CreateClient() below triggers host startup, and the shared
        // host is then initialized (and its scheduler started) without waiting for a retry.
        var migrationOptions = new DbContextOptionsBuilder<BankInfinityDbContext>()
            .UseNpgsql(_postgresContainer.GetConnectionString())
            .Options;

        await using (var migrationContext = new BankInfinityDbContext(migrationOptions))
        {
            await migrationContext.Database.MigrateAsync().ConfigureAwait(false);
        }

        ApiClient = CreateClient();
    }

    // Services and the web root only: configuration still comes from the environment variables above.
    // The web root stands in for the Angular build the container image publishes into wwwroot.
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder
            .UseWebRoot(Path.Combine(AppContext.BaseDirectory, "TestSupport", "wwwroot"))
            .ConfigureTestServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(EmailSender);
            });

    private static void SetEnvironmentVariable(string name, string value) =>
        Environment.SetEnvironmentVariable(name, value, EnvironmentVariableTarget.Process);

    private static int GetFreeTcpPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync().ConfigureAwait(false);
        await _postgresContainer.DisposeAsync().ConfigureAwait(false);
        await _rabbitMqContainer.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>Seeds an Active user directly (bypassing registration) then logs in through the
    /// real endpoint, so the returned client carries real cookies and the caller gets a matching
    /// CSRF token for subsequent state-changing requests.</summary>
    public Task<AuthenticatedClient> CreateAuthenticatedClientAsync(string email, string password) =>
        CreateAuthenticatedClientAsync(this, email, password);

    /// <summary>Same as the overload above, but logs in through <paramref name="host"/> — a host
    /// derived with <c>WithWebHostBuilder</c> that shares this fixture's database.</summary>
    public async Task<AuthenticatedClient> CreateAuthenticatedClientAsync(
        WebApplicationFactory<Program> host,
        string email,
        string password)
    {
        Guid userId;

        await using (var scope = Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();
            var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

            var user = User.Register("Integration Test User", EmailAddress.Create(email), passwordHasher.Hash(password), TermsOfService.CurrentVersion, DateTime.UtcNow);
            user.VerifyEmail();
            user.ApproveKyc();

            dbContext.Users.Add(user);
            await dbContext.SaveChangesAsync().ConfigureAwait(false);
            userId = user.Id;
        }

        var client = host.CreateClient();

        // The pre-login CSRF token is bound to the anonymous identity by ASP.NET Core's
        // antiforgery system, so it stops validating the instant this client authenticates —
        // it's only good for the login call itself.
        var preLoginCsrfToken = await FetchCsrfTokenAsync(client).ConfigureAwait(false);

        using var loginRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { email, password })
        };
        loginRequest.Headers.Add("X-CSRF-TOKEN", preLoginCsrfToken);

        var loginResponse = await client.SendAsync(loginRequest).ConfigureAwait(false);
        loginResponse.EnsureSuccessStatusCode();

        // Re-fetch now that the client is authenticated: this token is bound to the
        // authenticated identity and is the one every subsequent state-changing call must use.
        var postLoginCsrfToken = await FetchCsrfTokenAsync(client).ConfigureAwait(false);

        return new AuthenticatedClient(client, postLoginCsrfToken, userId);
    }

    /// <summary>GETs a CSRF token bound to whatever identity the client is currently authenticated as
    /// (anonymous if called before login) — antiforgery tokens are identity-bound, so this must be
    /// called again after any authentication state change (login, logout, refresh).</summary>
    public static async Task<string> FetchCsrfTokenAsync(HttpClient client)
    {
        var response = await client.GetAsync(new Uri("/api/auth/csrf-token", UriKind.Relative)).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<CsrfTokenResponse>().ConfigureAwait(false);
        return payload!.Token;
    }

    private sealed record CsrfTokenResponse([property: JsonPropertyName("token")] string Token);
}

public sealed record AuthenticatedClient(HttpClient Client, string CsrfToken, Guid UserId)
{
    /// <summary>Builds a POST request pre-tagged with the CSRF header this client's session needs.</summary>
    public HttpRequestMessage CreatePost(string url, object? body = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url);

        if (body is not null)
            request.Content = JsonContent.Create(body);

        request.Headers.Add("X-CSRF-TOKEN", CsrfToken);
        return request;
    }
}

[CollectionDefinition(nameof(IntegrationTestCollection))]
public sealed class IntegrationTestCollection : ICollectionFixture<IntegrationTestFixture>;
