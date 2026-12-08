// tests/BankInfinity.Api.IntegrationTests/CardTests.cs
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using BankInfinity.Api.IntegrationTests.TestSupport;
using BankInfinity.Application.Common.Interfaces.Cards;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;
using BankInfinity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace BankInfinity.Api.IntegrationTests;

[Collection(nameof(IntegrationTestCollection))]
public class CardTests(IntegrationTestFixture fixture)
{
    [Fact]
    public async Task Issue_OnOwnActiveAccount_ReturnsMaskedCardAndStoresOnlyProtectedNumber()
    {
        var auth = await CreateClientAsync("card-issue");
        var accountId = await AccountSeeding.SeedFundedAccountAsync(fixture, auth.UserId, 0m);

        using var response = await IssueAsync(auth, accountId);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var card = await response.Content.ReadFromJsonAsync<CardResponse>(TestContext.Current.CancellationToken);

        card!.AccountId.Should().Be(accountId);
        card.Last4.Should().MatchRegex("^[0-9]{4}$");
        card.Status.Should().Be((int)CardStatus.Active);
        card.CardholderName.Should().Be("INTEGRATION TEST USER");
        card.ExpiryYear.Should().Be(DateTime.UtcNow.Year + 3);
        card.ExpiryMonth.Should().Be(DateTime.UtcNow.Month);
        body.Should().NotContainAny("pan", "Pan", "cvv", "Cvv", "ciphertext");

        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();
        var protector = scope.ServiceProvider.GetRequiredService<ICardDataProtector>();
        var stored = await dbContext.Cards.AsNoTracking().SingleAsync(c => c.Id == card.Id, TestContext.Current.CancellationToken);

        var cardNumber = protector.Unprotect(stored.PanCiphertext, stored.PanKeyId);

        stored.PanKeyId.Should().Be("it1");
        stored.PanHash.Should().HaveCount(32);
        cardNumber.Value.Should().StartWith("990000").And.EndWith(card.Last4);
        System.Text.Encoding.ASCII.GetString(stored.PanCiphertext).Should().NotContain(cardNumber.Value);
    }

    [Fact]
    public async Task GetMine_ListsOnlyCallersCardsWithAccountIban()
    {
        var auth = await CreateClientAsync("card-list");
        var other = await CreateClientAsync("card-list-other");
        var accountId = await AccountSeeding.SeedFundedAccountAsync(fixture, auth.UserId, 0m);
        var otherAccountId = await AccountSeeding.SeedFundedAccountAsync(fixture, other.UserId, 0m);

        using (await IssueAsync(auth, accountId)) { }
        using (await IssueAsync(other, otherAccountId)) { }

        var cards = await auth.Client.GetFromJsonAsync<List<CardResponse>>("/api/cards", TestContext.Current.CancellationToken);

        var card = cards.Should().ContainSingle().Subject;
        card.AccountId.Should().Be(accountId);
        card.Iban.Should().Be(await GetIbanAsync(accountId));
    }

    [Fact]
    public async Task Issue_FourthCardOnAccount_ReturnsLimitReached_UntilOneIsTerminated()
    {
        var auth = await CreateClientAsync("card-limit");
        var accountId = await AccountSeeding.SeedFundedAccountAsync(fixture, auth.UserId, 0m);

        var issued = new List<CardResponse>();

        for (var i = 0; i < 3; i++)
        {
            using var created = await IssueAsync(auth, accountId);
            created.StatusCode.Should().Be(HttpStatusCode.Created);
            issued.Add((await created.Content.ReadFromJsonAsync<CardResponse>(TestContext.Current.CancellationToken))!);
        }

        using (var fourth = await IssueAsync(auth, accountId))
        {
            fourth.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await ReadTitleAsync(fourth)).Should().Be("card.limit_reached");
        }

        // A frozen card still counts toward the limit; a terminated one does not.
        using (var freeze = await PostAsync(auth, $"/api/cards/{issued[0].Id}/freeze"))
            freeze.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using (var stillLimited = await IssueAsync(auth, accountId))
            stillLimited.StatusCode.Should().Be(HttpStatusCode.Conflict);

        using (var terminate = await PostAsync(auth, $"/api/cards/{issued[1].Id}/terminate"))
            terminate.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var replacement = await IssueAsync(auth, accountId);
        replacement.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Issue_ConcurrentRequestsOnOneAccount_NeverExceedLimit()
    {
        var auth = await CreateClientAsync("card-race");
        var accountId = await AccountSeeding.SeedFundedAccountAsync(fixture, auth.UserId, 0m);

        var responses = await Task
            .WhenAll(Enumerable.Range(0, 6).Select(_ => IssueAsync(auth, accountId)))
            .WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(3);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(3);

        foreach (var response in responses)
            response.Dispose();

        (await CountCardsAsync(accountId)).Should().Be(3);
    }

    [Fact]
    public async Task Issue_OnFrozenAccount_IsRejected()
    {
        var auth = await CreateClientAsync("card-frozen-account");
        var accountId = await AccountSeeding.SeedFundedAccountAsync(fixture, auth.UserId, 0m);

        using (var freeze = await PostAsync(auth, $"/api/accounts/{accountId}/freeze"))
            freeze.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var response = await IssueAsync(auth, accountId);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadTitleAsync(response)).Should().Be("account.not_active");
        (await CountCardsAsync(accountId)).Should().Be(0);
    }

    [Fact]
    public async Task Issue_OnSomeoneElsesAccount_IsForbidden()
    {
        var owner = await CreateClientAsync("card-account-owner");
        var intruder = await CreateClientAsync("card-account-intruder");
        var accountId = await AccountSeeding.SeedFundedAccountAsync(fixture, owner.UserId, 0m);

        using var response = await IssueAsync(intruder, accountId);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ReadTitleAsync(response)).Should().Be("account.not_owned");
    }

    [Fact]
    public async Task CloseAccount_TerminatesItsCards()
    {
        var auth = await CreateClientAsync("card-close");
        var accountId = await AccountSeeding.SeedFundedAccountAsync(fixture, auth.UserId, 0m);

        using (await IssueAsync(auth, accountId)) { }

        using (var second = await IssueAsync(auth, accountId))
        {
            var frozenCard = await second.Content.ReadFromJsonAsync<CardResponse>(TestContext.Current.CancellationToken);
            using var freeze = await PostAsync(auth, $"/api/cards/{frozenCard!.Id}/freeze");
        }

        using var close = await PostAsync(auth, $"/api/accounts/{accountId}/close");
        close.StatusCode.Should().Be(HttpStatusCode.NoContent);

        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();
        var cards = await dbContext.Cards.AsNoTracking().Where(c => c.AccountId == accountId).ToListAsync(TestContext.Current.CancellationToken);

        cards.Should().HaveCount(2).And.AllSatisfy(card =>
        {
            card.Status.Should().Be(CardStatus.Terminated);
            card.TerminatedAtUtc.Should().NotBeNull();
        });
    }

    [Fact]
    public async Task FreezeUnfreezeTerminate_FollowTheStateMachine()
    {
        var auth = await CreateClientAsync("card-states");
        var accountId = await AccountSeeding.SeedFundedAccountAsync(fixture, auth.UserId, 0m);

        using var created = await IssueAsync(auth, accountId);
        var card = await created.Content.ReadFromJsonAsync<CardResponse>(TestContext.Current.CancellationToken);

        using (var unfreezeActive = await PostAsync(auth, $"/api/cards/{card!.Id}/unfreeze"))
        {
            unfreezeActive.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await ReadTitleAsync(unfreezeActive)).Should().Be("card.invalid_state");
        }

        using (var freeze = await PostAsync(auth, $"/api/cards/{card.Id}/freeze"))
            freeze.StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await GetStatusAsync(auth, card.Id)).Should().Be((int)CardStatus.Frozen);

        using (var unfreeze = await PostAsync(auth, $"/api/cards/{card.Id}/unfreeze"))
            unfreeze.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using (var terminate = await PostAsync(auth, $"/api/cards/{card.Id}/terminate"))
            terminate.StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await GetStatusAsync(auth, card.Id)).Should().Be((int)CardStatus.Terminated);

        using var terminateAgain = await PostAsync(auth, $"/api/cards/{card.Id}/terminate");
        terminateAgain.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadTitleAsync(terminateAgain)).Should().Be("card.invalid_state");
    }

    [Fact]
    public async Task CardActions_OnSomeoneElsesCard_AreForbidden()
    {
        var owner = await CreateClientAsync("card-owner");
        var intruder = await CreateClientAsync("card-intruder");
        var accountId = await AccountSeeding.SeedFundedAccountAsync(fixture, owner.UserId, 0m);

        using var created = await IssueAsync(owner, accountId);
        var card = await created.Content.ReadFromJsonAsync<CardResponse>(TestContext.Current.CancellationToken);

        foreach (var action in new[] { "freeze", "unfreeze", "terminate" })
        {
            using var response = await PostAsync(intruder, $"/api/cards/{card!.Id}/{action}");

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await ReadTitleAsync(response)).Should().Be("card.not_owned");
        }

        using var unknown = await PostAsync(owner, $"/api/cards/{Guid.NewGuid()}/freeze");
        unknown.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ReadTitleAsync(unknown)).Should().Be("card.not_found");
    }

    [Fact]
    public async Task PanHashIndex_RejectsASecondCardWithTheSameNumber()
    {
        var auth = await CreateClientAsync("card-pan-unique");
        var accountId = await AccountSeeding.SeedFundedAccountAsync(fixture, auth.UserId, 0m);

        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();
        var protector = scope.ServiceProvider.GetRequiredService<ICardDataProtector>();

        var account = await dbContext.Accounts.SingleAsync(a => a.Id == accountId, TestContext.Current.CancellationToken);
        var holder = await dbContext.Users.SingleAsync(u => u.Id == auth.UserId, TestContext.Current.CancellationToken);
        var cardNumber = CardNumber.Generate("990000");

        dbContext.Cards.Add(Card.Issue(account, holder, protector.Protect(cardNumber), 0, DateTime.UtcNow));
        dbContext.Cards.Add(Card.Issue(account, holder, protector.Protect(cardNumber), 1, DateTime.UtcNow));

        var act = () => dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<DbUpdateException>())
            .WithInnerException<PostgresException>()
            .Which.ConstraintName.Should().Be("IX_Cards_PanHash");
    }

    private Task<AuthenticatedClient> CreateClientAsync(string prefix) =>
        fixture.CreateAuthenticatedClientAsync($"{prefix}-{Guid.NewGuid():N}@example.com", "Password123!");

    private static Task<HttpResponseMessage> IssueAsync(AuthenticatedClient auth, Guid accountId) =>
        PostAsync(auth, $"/api/accounts/{accountId}/cards");

    private static async Task<HttpResponseMessage> PostAsync(AuthenticatedClient auth, string url)
    {
        using var request = auth.CreatePost(url);
        return await auth.Client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<string> ReadTitleAsync(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(TestContext.Current.CancellationToken);
        return problem!.Title;
    }

    private static async Task<int> GetStatusAsync(AuthenticatedClient auth, Guid cardId)
    {
        var cards = await auth.Client.GetFromJsonAsync<List<CardResponse>>("/api/cards", TestContext.Current.CancellationToken);
        return cards!.Single(c => c.Id == cardId).Status;
    }

    private async Task<int> CountCardsAsync(Guid accountId)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();

        return await dbContext.Cards.CountAsync(c => c.AccountId == accountId, TestContext.Current.CancellationToken);
    }

    private async Task<string> GetIbanAsync(Guid accountId)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();
        var account = await dbContext.Accounts.AsNoTracking().SingleAsync(a => a.Id == accountId, TestContext.Current.CancellationToken);

        return account.Iban.Value;
    }

    private sealed record ProblemResponse([property: JsonPropertyName("title")] string Title);

    private sealed record CardResponse(
        [property: JsonPropertyName("id")] Guid Id,
        [property: JsonPropertyName("accountId")] Guid AccountId,
        [property: JsonPropertyName("iban")] string Iban,
        [property: JsonPropertyName("last4")] string Last4,
        [property: JsonPropertyName("expiryMonth")] int ExpiryMonth,
        [property: JsonPropertyName("expiryYear")] int ExpiryYear,
        [property: JsonPropertyName("status")] int Status,
        [property: JsonPropertyName("cardholderName")] string CardholderName);
}
