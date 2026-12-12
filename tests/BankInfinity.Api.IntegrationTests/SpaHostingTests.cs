// tests/BankInfinity.Api.IntegrationTests/SpaHostingTests.cs
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using BankInfinity.Application.Common.Models;

namespace BankInfinity.Api.IntegrationTests;

[Collection(nameof(IntegrationTestCollection))]
public class SpaHostingTests(IntegrationTestFixture fixture)
{
    [Fact]
    public async Task Root_ServesTheSpaIndex()
    {
        using var response = await fixture.ApiClient.GetAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

        await ShouldBeSpaIndexAsync(response);
    }

    [Theory]
    [InlineData("/dashboard")]
    [InlineData("/accounts/0198f3c2-5d1e-7a40-9b6e-3c2f1a0d4e5b")]
    [InlineData("/apis")]
    [InlineData("/healthy")]
    public async Task ClientSideRoute_FallsBackToTheSpaIndex(string path)
    {
        using var response = await fixture.ApiClient.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

        await ShouldBeSpaIndexAsync(response);
    }

    [Theory]
    [InlineData("GET", "/api/does-not-exist")]
    [InlineData("POST", "/api/does-not-exist")]
    [InlineData("GET", "/API/Does-Not-Exist")]
    [InlineData("GET", "/api")]
    [InlineData("GET", "/health/does-not-exist")]
    public async Task UnknownServerRoute_Returns404ProblemDetails_NotTheSpa(string method, string path)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);

        using var response = await fixture.ApiClient.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(TestContext.Current.CancellationToken);
        problem!.Title.Should().Be(ErrorCodes.Common.NotFound);
        problem.Status.Should().Be(404);
    }

    [Fact]
    public async Task KnownApiRoute_WithAnotherMethod_StaysMethodNotAllowed()
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/auth/csrf-token");

        using var response = await fixture.ApiClient.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
    }

    [Fact]
    public async Task MissingStaticFile_Returns404_NotTheSpa()
    {
        using var response = await fixture.ApiClient.GetAsync(new Uri("/missing-chunk.js", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task HealthLive_IsServed()
    {
        using var response = await fixture.ApiClient.GetAsync(new Uri("/health/live", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Be("Healthy");
    }

    private static async Task ShouldBeSpaIndexAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Contain("<app-root></app-root>");
    }

    private sealed record ProblemResponse(
        [property: JsonPropertyName("title")] string Title,
        [property: JsonPropertyName("status")] int Status);
}
