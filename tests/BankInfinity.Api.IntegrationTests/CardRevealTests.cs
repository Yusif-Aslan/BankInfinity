// tests/BankInfinity.Api.IntegrationTests/CardRevealTests.cs
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using BankInfinity.Api.IntegrationTests.TestSupport;
using BankInfinity.Application.Common.Interfaces.Cards;
using BankInfinity.Domain.Enums;
using BankInfinity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BankInfinity.Api.IntegrationTests;

[Collection(nameof(IntegrationTestCollection))]
public class CardRevealTests(IntegrationTestFixture fixture)
{
    private const string Password = "Password123!";
    private const string ClientAddress = "203.0.113.50";

    [Fact]
    public async Task Reveal_WithWrongPassword_Returns401AndRecordsDenial()
    {
        var auth = await CreateClientAsync("reveal-wrong");
        var cardId = await IssueCardAsync(auth);

        using var response = await RevealAsync(auth, cardId, "WrongPassword123!");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await ReadTitleAsync(response)).Should().Be("user.invalid_credentials");
        (await GetAuditTrailAsync(cardId)).Should().Equal(CardAuditAction.Issued, CardAuditAction.RevealDenied);
    }

    [Fact]
    public async Task Reveal_WithCorrectPassword_ReturnsDetailsUncachedAndRecordsReveal()
    {
        var auth = await CreateClientAsync("reveal-ok");
        var cardId = await IssueCardAsync(auth);

        using var response = await RevealAsync(auth, cardId, Password);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        response.Headers.Pragma.Should().ContainSingle(p => p.Name == "no-cache");

        var revealed = await response.Content.ReadFromJsonAsync<RevealedCard>(TestContext.Current.CancellationToken);
        var (pan, expiryMonth, expiryYear, cvv) = await ReadStoredCardAsync(cardId);

        revealed!.Pan.Should().Be(pan);
        revealed.Cvv.Should().Be(cvv).And.MatchRegex("^[0-9]{3}$");
        revealed.ExpiryMonth.Should().Be(expiryMonth);
        revealed.ExpiryYear.Should().Be(expiryYear);

        (await GetAuditTrailAsync(cardId)).Should().Equal(CardAuditAction.Issued, CardAuditAction.Revealed);
    }

    [Fact]
    public async Task Reveal_TerminatedCard_Returns409NotUsable()
    {
        var auth = await CreateClientAsync("reveal-terminated");
        var cardId = await IssueCardAsync(auth);

        using (var terminate = auth.CreatePost($"/api/cards/{cardId}/terminate"))
        using (var terminated = await auth.Client.SendAsync(terminate, TestContext.Current.CancellationToken))
            terminated.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var response = await RevealAsync(auth, cardId, Password);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadTitleAsync(response)).Should().Be("card.not_usable");
        (await GetAuditTrailAsync(cardId)).Should().Equal(
            CardAuditAction.Issued, CardAuditAction.Terminated, CardAuditAction.RevealDenied);
    }

    [Fact]
    public async Task Reveal_SomeoneElsesCard_Returns404()
    {
        var owner = await CreateClientAsync("reveal-owner");
        var intruder = await CreateClientAsync("reveal-intruder");
        var cardId = await IssueCardAsync(owner);

        using var response = await RevealAsync(intruder, cardId, Password);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ReadTitleAsync(response)).Should().Be("card.not_found");
    }

    [Fact]
    public async Task Reveal_SixthAttemptWithinAnHour_IsRateLimitedWrongPasswordsIncluded()
    {
        var auth = await CreateClientAsync("reveal-limit");
        var cardId = await IssueCardAsync(auth);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var password = attempt % 2 == 0 ? "WrongPassword123!" : Password;

            using var allowed = await RevealAsync(auth, cardId, password);
            allowed.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Unauthorized);
        }

        using var rejected = await RevealAsync(auth, cardId, Password);

        rejected.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        (await ReadTitleAsync(rejected)).Should().Be("common.rate_limited");
        rejected.Headers.RetryAfter.Should().NotBeNull();

        // The budget is per user: another user's reveal is unaffected.
        var other = await CreateClientAsync("reveal-limit-other");
        var otherCardId = await IssueCardAsync(other);

        using var otherUser = await RevealAsync(other, otherCardId, Password);
        otherUser.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private Task<AuthenticatedClient> CreateClientAsync(string prefix) =>
        fixture.CreateAuthenticatedClientAsync($"{prefix}-{Guid.NewGuid():N}@example.com", Password);

    private async Task<Guid> IssueCardAsync(AuthenticatedClient auth)
    {
        var accountId = await AccountSeeding.SeedFundedAccountAsync(fixture, auth.UserId, 0m);
        return await CardSeeding.IssueAsync(auth, accountId);
    }

    private static async Task<HttpResponseMessage> RevealAsync(AuthenticatedClient auth, Guid cardId, string password)
    {
        using var request = auth.CreatePost($"/api/cards/{cardId}/reveal", new { password });
        request.Headers.TryAddWithoutValidation("X-Forwarded-For", ClientAddress);

        return await auth.Client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<string> ReadTitleAsync(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(TestContext.Current.CancellationToken);
        return problem!.Title;
    }

    private async Task<IReadOnlyList<CardAuditAction>> GetAuditTrailAsync(Guid cardId)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();

        var events = await dbContext.CardAuditEvents
            .AsNoTracking()
            .Where(e => e.CardId == cardId)
            .OrderBy(e => e.OccurredAtUtc)
            .ThenBy(e => e.Id)
            .ToListAsync(TestContext.Current.CancellationToken);

        // Reveal attempts carry the forwarded client address; issue and terminate are sent without one.
        events.Where(e => e.Action is CardAuditAction.Revealed or CardAuditAction.RevealDenied)
            .Should().AllSatisfy(e => e.IpAddress.Should().Be(ClientAddress));

        return events.Select(e => e.Action).ToList();
    }

    private async Task<(string Pan, int ExpiryMonth, int ExpiryYear, string Cvv)> ReadStoredCardAsync(Guid cardId)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();
        var protector = scope.ServiceProvider.GetRequiredService<ICardDataProtector>();
        var securityCodes = scope.ServiceProvider.GetRequiredService<ICardSecurityCodeService>();

        var card = await dbContext.Cards.AsNoTracking().SingleAsync(c => c.Id == cardId, TestContext.Current.CancellationToken);
        var cardNumber = protector.Unprotect(card.PanCiphertext, card.PanKeyId);

        return (
            cardNumber.Value,
            card.ExpiryMonth,
            card.ExpiryYear,
            securityCodes.DeriveSecurityCode(cardNumber, card.ExpiryMonth, card.ExpiryYear));
    }

    private sealed record ProblemResponse([property: JsonPropertyName("title")] string Title);

    private sealed record RevealedCard(
        [property: JsonPropertyName("pan")] string Pan,
        [property: JsonPropertyName("cvv")] string Cvv,
        [property: JsonPropertyName("expiryMonth")] int ExpiryMonth,
        [property: JsonPropertyName("expiryYear")] int ExpiryYear);
}
