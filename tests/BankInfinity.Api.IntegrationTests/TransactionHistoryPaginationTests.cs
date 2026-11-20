// tests/BankInfinity.Api.IntegrationTests/TransactionHistoryPaginationTests.cs
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;
using BankInfinity.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace BankInfinity.Api.IntegrationTests;

[Collection(nameof(IntegrationTestCollection))]
public class TransactionHistoryPaginationTests(IntegrationTestFixture fixture)
{
    private const int TotalTransactionCount = 37;
    private const int PageSize = 10;

    [Fact]
    public async Task CursorPagination_WalksFullHistoryWithNoDuplicatesAndNoGaps()
    {
        var auth = await fixture.CreateAuthenticatedClientAsync($"paging-{Guid.NewGuid():N}@example.com", "Password123!");
        var accountId = await SeedAccountWithTransactionsAsync(auth.UserId, TotalTransactionCount);

        var seenIds = new HashSet<Guid>();
        string? cursor = null;
        var pageCount = 0;

        do
        {
            var url = cursor is null
                ? $"/api/accounts/{accountId}/transactions?limit={PageSize}"
                : $"/api/accounts/{accountId}/transactions?limit={PageSize}&cursor={Uri.EscapeDataString(cursor)}";

            var page = await auth.Client.GetFromJsonAsync<TransactionHistoryPageResponse>(url, TestContext.Current.CancellationToken);
            page.Should().NotBeNull();

            foreach (var item in page!.Items)
                seenIds.Add(item.Id).Should().BeTrue("the same transaction must never appear on two pages");

            cursor = page.NextCursor;
            pageCount++;
            pageCount.Should().BeLessThan(20, "a pagination bug could otherwise loop forever");
        }
        while (cursor is not null);

        seenIds.Should().HaveCount(TotalTransactionCount, "walking every page must cover the full history with no gaps");
        pageCount.Should().Be((int)Math.Ceiling(TotalTransactionCount / (double)PageSize));
    }

    [Fact]
    public async Task MalformedCursor_DegradesToStartFromBeginningRatherThanErroring()
    {
        var auth = await fixture.CreateAuthenticatedClientAsync($"paging-bad-cursor-{Guid.NewGuid():N}@example.com", "Password123!");
        var accountId = await SeedAccountWithTransactionsAsync(auth.UserId, 5);

        var page = await auth.Client.GetFromJsonAsync<TransactionHistoryPageResponse>(
            $"/api/accounts/{accountId}/transactions?limit=10&cursor=not-a-real-cursor", TestContext.Current.CancellationToken);

        page.Should().NotBeNull();
        page!.Items.Should().HaveCount(5);
    }

    private async Task<Guid> SeedAccountWithTransactionsAsync(Guid userId, int count)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();

        var account = Account.Open(userId, AccountType.Checking, Currency.Usd);
        account.Credit(Money.Create(100_000m, Currency.Usd), "seed", null, TransactionType.Deposit);
        dbContext.Accounts.Add(account);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        for (var i = 0; i < count; i++)
        {
            var transaction = account.Debit(Money.Create(1m, Currency.Usd), $"txn-{i}", null, TransactionType.CardPurchase);
            dbContext.Transactions.Add(transaction);
        }

        dbContext.Accounts.Update(account);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        return account.Id;
    }

    private sealed record TransactionHistoryPageResponse(
        [property: JsonPropertyName("items")] List<TransactionItem> Items,
        [property: JsonPropertyName("nextCursor")] string? NextCursor,
        [property: JsonPropertyName("hasMore")] bool HasMore);

    private sealed record TransactionItem([property: JsonPropertyName("id")] Guid Id);
}
