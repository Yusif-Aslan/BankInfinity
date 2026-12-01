// tests/BankInfinity.Api.IntegrationTests/RegistrationTests.cs
using System.Net;
using System.Net.Http.Json;
using BankInfinity.Application.Common.Constants;
using BankInfinity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BankInfinity.Api.IntegrationTests;

[Collection(nameof(IntegrationTestCollection))]
public class RegistrationTests(IntegrationTestFixture fixture)
{
    [Fact]
    public async Task Register_WithoutAcceptingTerms_ReturnsBadRequest()
    {
        var email = $"no-terms-{Guid.NewGuid():N}@example.com";

        using var response = await PostRegisterAsync(new { fullName = "No Terms", email, password = "Password123!" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();
        (await dbContext.Users.AnyAsync(u => u.Email.Value == email, TestContext.Current.CancellationToken))
            .Should().BeFalse();
    }

    [Fact]
    public async Task Register_AcceptingTerms_StoresTermsVersionAndAcceptanceTime()
    {
        var email = $"terms-{Guid.NewGuid():N}@example.com";
        var before = DateTime.UtcNow;

        using var response = await PostRegisterAsync(new { fullName = "Terms Accepted", email, password = "Password123!", acceptTerms = true });

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();
        var user = await dbContext.Users.AsNoTracking().SingleAsync(u => u.Email.Value == email, TestContext.Current.CancellationToken);

        user.TermsVersion.Should().Be(TermsOfService.CurrentVersion);
        user.TermsAcceptedAtUtc.Should().NotBeNull();
        user.TermsAcceptedAtUtc!.Value.Should().BeOnOrAfter(before.AddSeconds(-1)).And.BeOnOrBefore(DateTime.UtcNow.AddSeconds(1));
    }

    private async Task<HttpResponseMessage> PostRegisterAsync(object body)
    {
        using var client = fixture.CreateClient();
        var csrfToken = await IntegrationTestFixture.FetchCsrfTokenAsync(client);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/users/register")
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Add("X-CSRF-TOKEN", csrfToken);

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
