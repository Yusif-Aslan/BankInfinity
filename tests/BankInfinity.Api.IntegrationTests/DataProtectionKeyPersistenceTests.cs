// tests/BankInfinity.Api.IntegrationTests/DataProtectionKeyPersistenceTests.cs
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using BankInfinity.Api.IntegrationTests.TestSupport;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace BankInfinity.Api.IntegrationTests;

[Collection(nameof(IntegrationTestCollection))]
public class DataProtectionKeyPersistenceTests(IntegrationTestFixture fixture)
{
    [Fact]
    public async Task AntiforgeryToken_IssuedBeforeARestart_IsStillAcceptedAfterIt()
    {
        await using var database = await ScratchDatabase.CreateAsync(fixture, migrate: true);

        string csrfCookie;
        string csrfToken;

        await using (var firstHost = database.CreateHost())
        {
            using var client = firstHost.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
            using var response = await client.GetAsync(new Uri("/api/auth/csrf-token", UriKind.Relative), TestContext.Current.CancellationToken);
            response.EnsureSuccessStatusCode();

            csrfCookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("bi_csrf=", StringComparison.Ordinal)).Split(';')[0];
            csrfToken = (await response.Content.ReadFromJsonAsync<CsrfTokenResponse>(TestContext.Current.CancellationToken))!.Token;
        }

        await using (var dbContext = database.CreateDbContext())
        {
            (await dbContext.DataProtectionKeys.CountAsync(TestContext.Current.CancellationToken)).Should().BeGreaterThan(0);
        }

        await using var secondHost = database.CreateHost();
        using var secondClient = secondHost.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var login = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { email = "nobody@example.com", password = "WrongPassword123!" })
        };
        login.Headers.Add("Cookie", csrfCookie);
        login.Headers.Add("X-CSRF-TOKEN", csrfToken);

        using var loginResponse = await secondClient.SendAsync(login, TestContext.Current.CancellationToken);

        // Past the antiforgery check: the only failure left is the unknown account.
        loginResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private sealed record CsrfTokenResponse([property: JsonPropertyName("token")] string Token);
}
