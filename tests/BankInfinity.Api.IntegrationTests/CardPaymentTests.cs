// tests/BankInfinity.Api.IntegrationTests/CardPaymentTests.cs
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using BankInfinity.Api.IntegrationTests.TestSupport;
using BankInfinity.Domain.Enums;
using BankInfinity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BankInfinity.Api.IntegrationTests;

[Collection(nameof(IntegrationTestCollection))]
public class CardPaymentTests(IntegrationTestFixture fixture)
{
    [Fact]
    public async Task Pay_WithActiveCard_Returns201StoresCardAndShowsItInHistory()
    {
        var auth = await CreateClientAsync("pay-active");
        var accountId = await AccountSeeding.SeedFundedAccountAsync(fixture, auth.UserId, 100m);
        var cardId = await CardSeeding.IssueAsync(auth, accountId);

        using var response = await PayAsync(auth, cardId, 12.34m, "Corner Bakery");

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await response.Content.ReadFromJsonAsync<TransactionResponse>(TestContext.Current.CancellationToken);

        created!.AccountId.Should().Be(accountId);
        created.Type.Should().Be((int)TransactionType.CardPurchase);
        created.Description.Should().Be("Corner Bakery");
        created.CardLast4.Should().MatchRegex("^[0-9]{4}$");
        (await AccountSeeding.GetBalanceAsync(auth, accountId)).Should().Be(87.66m);

        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();
            var stored = await dbContext.Transactions.AsNoTracking().SingleAsync(t => t.Id == created.Id, TestContext.Current.CancellationToken);

            stored.CardId.Should().Be(cardId);
        }

        var history = await auth.Client.GetFromJsonAsync<HistoryResponse>(
            $"/api/accounts/{accountId}/transactions", TestContext.Current.CancellationToken);

        var purchase = history!.Items.Single(t => t.Id == created.Id);
        purchase.Description.Should().Be("Corner Bakery");
        purchase.CardLast4.Should().Be(created.CardLast4);
    }

    [Theory]
    [InlineData("freeze")]
    [InlineData("terminate")]
    public async Task Pay_WithFrozenOrTerminatedCard_Returns409NotUsable(string action)
    {
        var auth = await CreateClientAsync($"pay-{action}");
        var accountId = await AccountSeeding.SeedFundedAccountAsync(fixture, auth.UserId, 100m);
        var cardId = await CardSeeding.IssueAsync(auth, accountId);

        using (var request = auth.CreatePost($"/api/cards/{cardId}/{action}"))
        using (var changed = await auth.Client.SendAsync(request, TestContext.Current.CancellationToken))
            changed.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var response = await PayAsync(auth, cardId, 5m, "Shop");

        await ShouldBeNotUsableAsync(response);
        (await AccountSeeding.GetBalanceAsync(auth, accountId)).Should().Be(100m);
    }

    [Fact]
    public async Task Pay_WithExpiredCard_Returns409NotUsable()
    {
        var auth = await CreateClientAsync("pay-expired");
        var accountId = await AccountSeeding.SeedFundedAccountAsync(fixture, auth.UserId, 100m);
        var cardId = await CardSeeding.SeedExpiredCardAsync(fixture, auth.UserId, accountId);

        using var response = await PayAsync(auth, cardId, 5m, "Shop");

        await ShouldBeNotUsableAsync(response);
        (await AccountSeeding.GetBalanceAsync(auth, accountId)).Should().Be(100m);
    }

    [Fact]
    public async Task Pay_WithSomeoneElsesCard_Returns404()
    {
        var owner = await CreateClientAsync("pay-owner");
        var intruder = await CreateClientAsync("pay-intruder");
        var accountId = await AccountSeeding.SeedFundedAccountAsync(fixture, owner.UserId, 100m);
        var cardId = await CardSeeding.IssueAsync(owner, accountId);

        using var response = await PayAsync(intruder, cardId, 5m, "Shop");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.Content.ReadFromJsonAsync<ProblemResponse>(TestContext.Current.CancellationToken))!
            .Title.Should().Be("card.not_found");
    }

    private Task<AuthenticatedClient> CreateClientAsync(string prefix) =>
        fixture.CreateAuthenticatedClientAsync($"{prefix}-{Guid.NewGuid():N}@example.com", "Password123!");

    private static async Task<HttpResponseMessage> PayAsync(AuthenticatedClient auth, Guid cardId, decimal amount, string description)
    {
        using var request = auth.CreatePost("/api/transactions", new { cardId, amount, description });
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());

        return await auth.Client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task ShouldBeNotUsableAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(TestContext.Current.CancellationToken);
        problem!.Title.Should().Be("card.not_usable");
    }

    private sealed record ProblemResponse([property: JsonPropertyName("title")] string Title);

    private sealed record TransactionResponse(
        [property: JsonPropertyName("id")] Guid Id,
        [property: JsonPropertyName("accountId")] Guid AccountId,
        [property: JsonPropertyName("type")] int Type,
        [property: JsonPropertyName("description")] string Description,
        [property: JsonPropertyName("cardLast4")] string? CardLast4);

    private sealed record HistoryResponse([property: JsonPropertyName("items")] List<TransactionResponse> Items);
}
