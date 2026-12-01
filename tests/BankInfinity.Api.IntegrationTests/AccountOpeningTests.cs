// tests/BankInfinity.Api.IntegrationTests/AccountOpeningTests.cs
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using BankInfinity.Domain.Enums;
using BankInfinity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BankInfinity.Api.IntegrationTests;

/// <summary>
/// A user holds at most one non-closed account per (type, currency). The handler checks first;
/// the partial unique index IX_Accounts_UserId_Type_Currency_Open settles requests that race
/// past that check.
/// </summary>
[Collection(nameof(IntegrationTestCollection))]
public class AccountOpeningTests(IntegrationTestFixture fixture)
{
    [Fact]
    public async Task ConcurrentOpenRequestsForSameTypeAndCurrency_ExactlyOneSucceedsAndOneRowExists()
    {
        var auth = await fixture.CreateAuthenticatedClientAsync($"open-race-{Guid.NewGuid():N}@example.com", "Password123!");

        var responses = await Task
            .WhenAll(
                SendOpenAsync(auth, AccountType.Checking, Currency.Eur),
                SendOpenAsync(auth, AccountType.Checking, Currency.Eur))
            .WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        responses.Select(r => r.StatusCode).Should().BeEquivalentTo([HttpStatusCode.Created, HttpStatusCode.Conflict]);

        var conflict = responses.Single(r => r.StatusCode == HttpStatusCode.Conflict);
        var problem = await conflict.Content.ReadFromJsonAsync<ProblemResponse>(TestContext.Current.CancellationToken);
        problem!.Title.Should().Be("account.already_exists");

        (await CountAccountsAsync(auth.UserId, AccountType.Checking, Currency.Eur)).Should().Be(1);
    }

    [Fact]
    public async Task OpenCloseOpenAgain_SameTypeAndCurrency_SecondOpenSucceeds()
    {
        var auth = await fixture.CreateAuthenticatedClientAsync($"open-reopen-{Guid.NewGuid():N}@example.com", "Password123!");

        using var firstOpen = await SendOpenAsync(auth, AccountType.Savings, Currency.Pln);
        firstOpen.StatusCode.Should().Be(HttpStatusCode.Created);
        var firstAccount = await firstOpen.Content.ReadFromJsonAsync<AccountResponse>(TestContext.Current.CancellationToken);

        using var closeRequest = auth.CreatePost($"/api/accounts/{firstAccount!.Id}/close");
        using var close = await auth.Client.SendAsync(closeRequest, TestContext.Current.CancellationToken);
        close.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var secondOpen = await SendOpenAsync(auth, AccountType.Savings, Currency.Pln);
        secondOpen.StatusCode.Should().Be(HttpStatusCode.Created);
        var secondAccount = await secondOpen.Content.ReadFromJsonAsync<AccountResponse>(TestContext.Current.CancellationToken);

        secondAccount!.Id.Should().NotBe(firstAccount.Id);
        (await CountAccountsAsync(auth.UserId, AccountType.Savings, Currency.Pln)).Should().Be(2);
    }

    private static async Task<HttpResponseMessage> SendOpenAsync(AuthenticatedClient auth, AccountType type, Currency currency)
    {
        using var request = auth.CreatePost("/api/accounts", new { type, currency });
        return await auth.Client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<int> CountAccountsAsync(Guid userId, AccountType type, Currency currency)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();

        return await dbContext.Accounts.CountAsync(
            a => a.UserId == userId && a.Type == type && a.Balance.Currency == currency,
            TestContext.Current.CancellationToken);
    }

    private sealed record ProblemResponse([property: JsonPropertyName("title")] string Title);

    private sealed record AccountResponse([property: JsonPropertyName("id")] Guid Id);
}
