// tests/BankInfinity.Api.IntegrationTests/RateLimitingTests.cs
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using BankInfinity.Application.Common.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace BankInfinity.Api.IntegrationTests;

[Collection(nameof(IntegrationTestCollection))]
public class RateLimitingTests(IntegrationTestFixture fixture)
{
    private const int LoginPermitLimit = 10;

    [Fact]
    public async Task Login_EleventhRequestWithinAMinuteFromOneIp_IsRejectedWith429AndRetryAfter()
    {
        await using var factory = CreateFactoryWithLoginLimit();
        using var client = factory.CreateClient();
        var csrfToken = await IntegrationTestFixture.FetchCsrfTokenAsync(client);

        for (var attempt = 0; attempt < LoginPermitLimit; attempt++)
        {
            using var allowed = await PostLoginAsync(client, csrfToken, "203.0.113.10");
            allowed.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        using var rejected = await PostLoginAsync(client, csrfToken, "203.0.113.10");

        rejected.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        rejected.Headers.RetryAfter.Should().NotBeNull();
        rejected.Headers.RetryAfter!.Delta.Should().BeGreaterThan(TimeSpan.Zero);

        var problem = await rejected.Content.ReadFromJsonAsync<ProblemResponse>(TestContext.Current.CancellationToken);
        problem!.Title.Should().Be(ErrorCodes.Common.RateLimited);

        // A different client address has its own budget.
        using var otherIp = await PostLoginAsync(client, csrfToken, "203.0.113.11");
        otherIp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_ForwardedForChain_PartitionsByTheAddressTheIngressAppended()
    {
        await using var factory = CreateFactoryWithLoginLimit();
        using var client = factory.CreateClient();
        var csrfToken = await IntegrationTestFixture.FetchCsrfTokenAsync(client);

        // The ingress appends the address it saw; anything before it was written by the client.
        for (var attempt = 0; attempt < LoginPermitLimit; attempt++)
        {
            using var allowed = await PostLoginAsync(client, csrfToken, $"198.51.100.{attempt}, 203.0.113.20");
            allowed.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        using var sameClient = await PostLoginAsync(client, csrfToken, "198.51.100.99, 203.0.113.20");
        sameClient.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);

        using var otherClient = await PostLoginAsync(client, csrfToken, "203.0.113.21");
        otherClient.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // Its own host: the shared fixture runs with limits far too high to ever be reached.
    private WebApplicationFactory<Program> CreateFactoryWithLoginLimit() =>
        fixture.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimiting:LoginPermitLimit"] = LoginPermitLimit.ToString(CultureInfo.InvariantCulture)
            })));

    private static async Task<HttpResponseMessage> PostLoginAsync(HttpClient client, string csrfToken, string forwardedFor)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { email = "nobody@example.com", password = "WrongPassword123!" })
        };
        request.Headers.Add("X-CSRF-TOKEN", csrfToken);
        request.Headers.TryAddWithoutValidation("X-Forwarded-For", forwardedFor);

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private sealed record ProblemResponse([property: JsonPropertyName("title")] string Title);
}
