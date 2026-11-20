// tests/BankInfinity.Api.IntegrationTests/IdempotencyTests.cs
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using BankInfinity.Api.IntegrationTests.TestSupport;

namespace BankInfinity.Api.IntegrationTests;

[Collection(nameof(IntegrationTestCollection))]
public class IdempotencyTests(IntegrationTestFixture fixture)
{
    [Fact]
    public async Task ReplayingSameKeyAndPayload_ReturnsCachedResponseWithoutDoubleProcessing()
    {
        var auth = await fixture.CreateAuthenticatedClientAsync($"idem-{Guid.NewGuid():N}@example.com", "Password123!");
        var (senderId, receiverId) = await AccountSeeding.SeedTwoFundedAccountsAsync(fixture, auth.UserId, 1000m, 0m);

        var idempotencyKey = Guid.NewGuid().ToString();
        var body = new { senderAccountId = senderId, receiverAccountId = receiverId, amount = 100m, description = "idempotency test" };

        var firstResponse = await SendTransferAsync(auth, body, idempotencyKey);
        firstResponse.EnsureSuccessStatusCode();
        var firstPayload = await firstResponse.Content.ReadFromJsonAsync<TransferResultResponse>(TestContext.Current.CancellationToken);

        var secondResponse = await SendTransferAsync(auth, body, idempotencyKey);
        secondResponse.EnsureSuccessStatusCode();
        var secondPayload = await secondResponse.Content.ReadFromJsonAsync<TransferResultResponse>(TestContext.Current.CancellationToken);

        secondPayload!.TransferGroupId.Should().Be(firstPayload!.TransferGroupId);

        var senderBalance = await AccountSeeding.GetBalanceAsync(auth, senderId);
        senderBalance.Should().Be(900m); // debited exactly once, not twice
    }

    [Fact]
    public async Task ReusingKeyWithADifferentPayload_ReturnsConflict()
    {
        var auth = await fixture.CreateAuthenticatedClientAsync($"idem-mismatch-{Guid.NewGuid():N}@example.com", "Password123!");
        var (senderId, receiverId) = await AccountSeeding.SeedTwoFundedAccountsAsync(fixture, auth.UserId, 1000m, 0m);

        var idempotencyKey = Guid.NewGuid().ToString();

        var firstResponse = await SendTransferAsync(
            auth,
            new { senderAccountId = senderId, receiverAccountId = receiverId, amount = 50m, description = "first" },
            idempotencyKey);
        firstResponse.EnsureSuccessStatusCode();

        var secondResponse = await SendTransferAsync(
            auth,
            new { senderAccountId = senderId, receiverAccountId = receiverId, amount = 999m, description = "different payload" },
            idempotencyKey);

        secondResponse.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task MissingIdempotencyKeyHeader_ReturnsValidationError()
    {
        var auth = await fixture.CreateAuthenticatedClientAsync($"idem-missing-{Guid.NewGuid():N}@example.com", "Password123!");
        var (senderId, receiverId) = await AccountSeeding.SeedTwoFundedAccountsAsync(fixture, auth.UserId, 1000m, 0m);

        using var request = auth.CreatePost("/api/transfers", new
        {
            senderAccountId = senderId,
            receiverAccountId = receiverId,
            amount = 50m,
            description = "no key"
        });

        var response = await auth.Client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private static async Task<HttpResponseMessage> SendTransferAsync(AuthenticatedClient auth, object body, string idempotencyKey)
    {
        using var request = auth.CreatePost("/api/transfers", body);
        request.Headers.Add("Idempotency-Key", idempotencyKey);

        return await auth.Client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private sealed record TransferResultResponse([property: JsonPropertyName("transferGroupId")] Guid TransferGroupId);
}
