// tests/BankInfinity.Api.IntegrationTests/LoginLockoutTests.cs
using System.Net;
using System.Net.Http.Json;
using BankInfinity.Application.Common.Constants;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.ValueObjects;
using BankInfinity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BankInfinity.Api.IntegrationTests;

[Collection(nameof(IntegrationTestCollection))]
public class LoginLockoutTests(IntegrationTestFixture fixture)
{
    private const string Password = "Password123!";
    private const string WrongPassword = "WrongPassword123!";

    [Fact]
    public async Task Login_AfterFiveWrongPasswords_RejectsTheCorrectPasswordWithInvalidCredentials()
    {
        var (_, email) = await SeedActiveUserAsync();
        using var client = fixture.CreateClient();
        var csrfToken = await IntegrationTestFixture.FetchCsrfTokenAsync(client);

        await FailLoginRepeatedlyAsync(client, csrfToken, email, User.MaxFailedLoginAttempts);

        using var response = await PostLoginAsync(client, csrfToken, email, Password);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
            .Should().Contain("user.invalid_credentials");
    }

    [Fact]
    public async Task Login_AfterLockoutWindow_SucceedsAndResetsTheFailureCounter()
    {
        var (userId, email) = await SeedActiveUserAsync();
        using var client = fixture.CreateClient();
        var csrfToken = await IntegrationTestFixture.FetchCsrfTokenAsync(client);

        await FailLoginRepeatedlyAsync(client, csrfToken, email, User.MaxFailedLoginAttempts);

        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();
            await dbContext.Users
                .Where(u => u.Id == userId)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(u => u.LockoutEndUtc, DateTime.UtcNow.AddSeconds(-1)),
                    TestContext.Current.CancellationToken);
        }

        // One more mistake after the window, so the reset below is observable.
        await FailLoginRepeatedlyAsync(client, csrfToken, email, 1);

        using var response = await PostLoginAsync(client, csrfToken, email, Password);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();
            var user = await dbContext.Users.AsNoTracking().SingleAsync(u => u.Id == userId, TestContext.Current.CancellationToken);

            user.FailedLoginAttempts.Should().Be(0);
            user.LockoutEndUtc.Should().BeNull();
        }
    }

    private async Task<(Guid UserId, string Email)> SeedActiveUserAsync()
    {
        var email = $"lockout-{Guid.NewGuid():N}@example.com";

        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        var user = User.Register("Lockout Test", EmailAddress.Create(email), passwordHasher.Hash(Password), TermsOfService.CurrentVersion, DateTime.UtcNow);
        user.VerifyEmail();
        user.ApproveKyc();

        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        return (user.Id, email);
    }

    private static async Task FailLoginRepeatedlyAsync(HttpClient client, string csrfToken, string email, int attempts)
    {
        for (var attempt = 0; attempt < attempts; attempt++)
        {
            using var response = await PostLoginAsync(client, csrfToken, email, WrongPassword);
            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }
    }

    private static async Task<HttpResponseMessage> PostLoginAsync(HttpClient client, string csrfToken, string email, string password)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { email, password })
        };
        request.Headers.Add("X-CSRF-TOKEN", csrfToken);

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
