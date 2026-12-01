// tests/BankInfinity.Api.IntegrationTests/AuthEndpointTests.cs
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using BankInfinity.Application.Common.Constants;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.ValueObjects;
using BankInfinity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace BankInfinity.Api.IntegrationTests;

[Collection(nameof(IntegrationTestCollection))]
public class AuthEndpointTests(IntegrationTestFixture fixture)
{
    [Fact]
    public async Task Login_ValidCredentials_IssuesCookiesThatAuthorizeSubsequentRequests()
    {
        var auth = await fixture.CreateAuthenticatedClientAsync($"login-{Guid.NewGuid():N}@example.com", "Password123!");

        var response = await auth.Client.GetAsync(new Uri($"/api/users/{auth.UserId}", UriKind.Relative), TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeTrue();
    }

    [Fact]
    public async Task Refresh_ValidRefreshCookie_RotatesAndIssuesNewWorkingCookies()
    {
        var auth = await fixture.CreateAuthenticatedClientAsync($"refresh-{Guid.NewGuid():N}@example.com", "Password123!");

        using var refreshRequest = auth.CreatePost("/api/auth/refresh");
        var refreshResponse = await auth.Client.SendAsync(refreshRequest, TestContext.Current.CancellationToken);

        refreshResponse.IsSuccessStatusCode.Should().BeTrue();

        // The rotated cookies must still authorize requests.
        var meResponse = await auth.Client.GetAsync(new Uri($"/api/users/{auth.UserId}", UriKind.Relative), TestContext.Current.CancellationToken);
        meResponse.IsSuccessStatusCode.Should().BeTrue();
    }

    [Fact]
    public async Task Refresh_ReplayingARevokedToken_IsDetectedAsReuseAndBlocksTheEntireFamily()
    {
        var email = $"reuse-{Guid.NewGuid():N}@example.com";
        const string password = "Password123!";

        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();
            var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

            var user = User.Register("Reuse Test", EmailAddress.Create(email), passwordHasher.Hash(password), TermsOfService.CurrentVersion, DateTime.UtcNow);
            user.VerifyEmail();
            user.ApproveKyc();

            dbContext.Users.Add(user);
            await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using var client = fixture.CreateClient();

        // Pre-login token: identity-bound to "anonymous", only valid for the login call itself.
        var preLoginCsrfResponse = await client.GetAsync(new Uri("/api/auth/csrf-token", UriKind.Relative), TestContext.Current.CancellationToken);
        var preLoginCsrfToken = (await preLoginCsrfResponse.Content.ReadFromJsonAsync<CsrfTokenResponse>(TestContext.Current.CancellationToken))!.Token;

        using var loginRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { email, password })
        };
        loginRequest.Headers.Add("X-CSRF-TOKEN", preLoginCsrfToken);
        var loginResponse = await client.SendAsync(loginRequest, TestContext.Current.CancellationToken);
        loginResponse.EnsureSuccessStatusCode();

        var originalRefreshToken = ExtractRawCookieValue(loginResponse, "bi_refresh_token");

        // Re-fetch now that the client is authenticated — this is the token every subsequent
        // state-changing call on this session must use.
        var csrfResponse = await client.GetAsync(new Uri("/api/auth/csrf-token", UriKind.Relative), TestContext.Current.CancellationToken);
        var csrfToken = (await csrfResponse.Content.ReadFromJsonAsync<CsrfTokenResponse>(TestContext.Current.CancellationToken))!.Token;

        // First refresh rotates the token — the shared client's cookie jar now holds the NEW one.
        using var firstRefresh = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        firstRefresh.Headers.Add("X-CSRF-TOKEN", csrfToken);
        var firstRefreshResponse = await client.SendAsync(firstRefresh, TestContext.Current.CancellationToken);
        firstRefreshResponse.EnsureSuccessStatusCode();

        // Replay the ORIGINAL (now-revoked) refresh token on an independent client with no
        // shared cookie jar, simulating a leaked token being reused by an attacker who has the
        // refresh token but not the victim's session. Antiforgery tokens are identity-bound
        // (same as the pre/post-login split above), so this client must mint its own — reusing
        // the authenticated client's pairing would fail CSRF validation (403) before ever
        // reaching the reuse-detection logic this test actually exercises, since /api/auth/refresh
        // sees this request as anonymous (no access-token cookie is being sent).
        using var replayClient = fixture.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        using var replayCsrfRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/csrf-token");
        var replayCsrfResponse = await replayClient.SendAsync(replayCsrfRequest, TestContext.Current.CancellationToken);
        var replayCsrfCookie = ExtractRawCookieValue(replayCsrfResponse, "bi_csrf");
        var replayCsrfToken = (await replayCsrfResponse.Content.ReadFromJsonAsync<CsrfTokenResponse>(TestContext.Current.CancellationToken))!.Token;

        using var replayRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        replayRequest.Headers.Add("Cookie", $"bi_csrf={replayCsrfCookie}; bi_refresh_token={originalRefreshToken}");
        replayRequest.Headers.Add("X-CSRF-TOKEN", replayCsrfToken);
        var replayResponse = await replayClient.SendAsync(replayRequest, TestContext.Current.CancellationToken);

        replayResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // The entire family — including the token issued by the first refresh — is now revoked.
        using var secondRefresh = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        secondRefresh.Headers.Add("X-CSRF-TOKEN", csrfToken);
        var secondRefreshResponse = await client.SendAsync(secondRefresh, TestContext.Current.CancellationToken);

        secondRefreshResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private static string ExtractRawCookieValue(HttpResponseMessage response, string cookieName)
    {
        var setCookieHeaders = response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values
            : [];

        foreach (var header in setCookieHeaders)
        {
            var namePrefix = $"{cookieName}=";

            if (!header.StartsWith(namePrefix, StringComparison.Ordinal))
                continue;

            var valueAndAttributes = header[namePrefix.Length..];
            var semicolonIndex = valueAndAttributes.IndexOf(';');

            return semicolonIndex >= 0 ? valueAndAttributes[..semicolonIndex] : valueAndAttributes;
        }

        throw new InvalidOperationException($"Cookie '{cookieName}' was not set on the response.");
    }

    private sealed record CsrfTokenResponse([property: JsonPropertyName("token")] string Token);
}
