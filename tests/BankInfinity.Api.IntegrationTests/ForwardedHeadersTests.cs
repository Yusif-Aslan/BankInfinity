// tests/BankInfinity.Api.IntegrationTests/ForwardedHeadersTests.cs
using Microsoft.AspNetCore.Mvc.Testing;

namespace BankInfinity.Api.IntegrationTests;

[Collection(nameof(IntegrationTestCollection))]
public class ForwardedHeadersTests(IntegrationTestFixture fixture)
{
    // The antiforgery cookie uses CookieSecurePolicy.SameAsRequest, so its Secure flag shows the
    // scheme the app resolved for the request.
    [Fact]
    public async Task ForwardedProtoHttps_IsTreatedAsHttps()
    {
        var attributes = await GetCsrfCookieAttributesAsync("https");

        attributes.Should().Contain("secure");
    }

    [Fact]
    public async Task WithoutForwardedProto_ThePlainHttpRequestIsNotTreatedAsHttps()
    {
        var attributes = await GetCsrfCookieAttributesAsync(forwardedProto: null);

        attributes.Should().NotContain("secure");
    }

    private async Task<IReadOnlyList<string>> GetCsrfCookieAttributesAsync(string? forwardedProto)
    {
        using var client = fixture.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/csrf-token");

        if (forwardedProto is not null)
            request.Headers.TryAddWithoutValidation("X-Forwarded-Proto", forwardedProto);

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();

        var setCookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("bi_csrf=", StringComparison.Ordinal));

        // Attributes only: the cookie value itself is random text.
        return setCookie.Split(';').Skip(1).Select(attribute => attribute.Trim().ToLowerInvariant()).ToList();
    }
}
