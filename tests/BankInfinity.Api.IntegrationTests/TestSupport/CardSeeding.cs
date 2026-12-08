// tests/BankInfinity.Api.IntegrationTests/TestSupport/CardSeeding.cs
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using BankInfinity.Application.Common.Interfaces.Cards;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.ValueObjects;
using BankInfinity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BankInfinity.Api.IntegrationTests.TestSupport;

internal static class CardSeeding
{
    /// <summary>Issues through the real endpoint, so the card has a real protected number and an audit row.</summary>
    public static async Task<Guid> IssueAsync(AuthenticatedClient auth, Guid accountId)
    {
        using var request = auth.CreatePost($"/api/accounts/{accountId}/cards");
        using var response = await auth.Client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(false);

        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var card = await response.Content
            .ReadFromJsonAsync<IssuedCard>(TestContext.Current.CancellationToken)
            .ConfigureAwait(false);

        return card!.Id;
    }

    /// <summary>A card issued long enough ago to be past its expiry month — the API cannot backdate one.</summary>
    public static async Task<Guid> SeedExpiredCardAsync(IntegrationTestFixture fixture, Guid userId, Guid accountId)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();
        var protector = scope.ServiceProvider.GetRequiredService<ICardDataProtector>();

        var account = await dbContext.Accounts.SingleAsync(a => a.Id == accountId).ConfigureAwait(false);
        var holder = await dbContext.Users.SingleAsync(u => u.Id == userId).ConfigureAwait(false);
        var issuedAt = DateTime.UtcNow.AddMonths(-(Card.ValidityMonths + 2));

        var card = Card.Issue(account, holder, protector.Protect(CardNumber.Generate("990000")), 0, issuedAt);

        dbContext.Cards.Add(card);
        await dbContext.SaveChangesAsync().ConfigureAwait(false);

        return card.Id;
    }

    private sealed record IssuedCard([property: JsonPropertyName("id")] Guid Id);
}
