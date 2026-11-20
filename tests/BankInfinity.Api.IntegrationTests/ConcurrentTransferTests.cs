// tests/BankInfinity.Api.IntegrationTests/ConcurrentTransferTests.cs
using System.Net;
using BankInfinity.Api.IntegrationTests.TestSupport;

namespace BankInfinity.Api.IntegrationTests;

/// <summary>
/// The single most important test in the suite: proves the ascending-Id lock ordering in
/// <c>IAccountRepository.GetForUpdateOrderedAsync</c> actually prevents deadlocks under real
/// concurrent load, and that no transfer silently loses an update.
/// </summary>
[Collection(nameof(IntegrationTestCollection))]
public class ConcurrentTransferTests(IntegrationTestFixture fixture)
{
    [Fact]
    public async Task OpposingConcurrentTransfers_NeverDeadlockAndConserveTotalBalance()
    {
        var auth = await fixture.CreateAuthenticatedClientAsync($"concurrent-{Guid.NewGuid():N}@example.com", "Password123!");
        var (accountAId, accountBId) = await AccountSeeding.SeedTwoFundedAccountsAsync(fixture, auth.UserId, 5000m, 5000m);

        const int pairCount = 15;
        const decimal transferAmount = 10m;

        var tasks = new List<Task<HttpResponseMessage>>();

        for (var i = 0; i < pairCount; i++)
        {
            tasks.Add(SendTransferAsync(auth, accountAId, accountBId, transferAmount, $"a-to-b-{i}"));
            tasks.Add(SendTransferAsync(auth, accountBId, accountAId, transferAmount, $"b-to-a-{i}"));
        }

        // The critical assertion: Task.WhenAll must complete at all (a real deadlock would hang
        // every one of these requests until the ASP.NET Core request timeout, if not forever).
        var responses = await Task.WhenAll(tasks).WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

        responses.Should().OnlyContain(r => r.IsSuccessStatusCode || r.StatusCode == HttpStatusCode.Conflict);

        var finalBalanceA = await AccountSeeding.GetBalanceAsync(auth, accountAId);
        var finalBalanceB = await AccountSeeding.GetBalanceAsync(auth, accountBId);

        // Same-amount opposing transfers net to zero — no lost update, no phantom money.
        (finalBalanceA + finalBalanceB).Should().Be(10_000m);
    }

    private static async Task<HttpResponseMessage> SendTransferAsync(
        AuthenticatedClient auth,
        Guid senderId,
        Guid receiverId,
        decimal amount,
        string idempotencyKey)
    {
        using var request = auth.CreatePost("/api/transfers", new
        {
            senderAccountId = senderId,
            receiverAccountId = receiverId,
            amount,
            description = "concurrent transfer test"
        });

        request.Headers.Add("Idempotency-Key", idempotencyKey);

        return await auth.Client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
