// tests/BankInfinity.Api.IntegrationTests/AccountLookupTests.cs
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using BankInfinity.Domain.Common;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Api.IntegrationTests;

/// <summary>Accounts are addressed by IBAN on the wire: "iban" in account payloads, ?iban= on lookup.</summary>
[Collection(nameof(IntegrationTestCollection))]
public class AccountLookupTests(IntegrationTestFixture fixture)
{
    [Fact]
    public async Task OpenedAccount_ExposesIbanAndIsFoundByItsPastedDisplayForm()
    {
        var owner = await fixture.CreateAuthenticatedClientAsync($"iban-owner-{Guid.NewGuid():N}@example.com", "Password123!");
        var payer = await fixture.CreateAuthenticatedClientAsync($"iban-payer-{Guid.NewGuid():N}@example.com", "Password123!");

        using var openRequest = owner.CreatePost("/api/accounts", new { type = AccountType.Checking, currency = Currency.Pln });
        using var open = await owner.Client.SendAsync(openRequest, TestContext.Current.CancellationToken);
        open.StatusCode.Should().Be(HttpStatusCode.Created);
        var opened = await open.Content.ReadFromJsonAsync<AccountResponse>(TestContext.Current.CancellationToken);

        Iban.TryParse(opened!.Iban, out var iban).Should().BeTrue();
        iban.Value.Should().Be(opened.Iban, "the API returns the electronic format");
        iban.SortCode.Should().Be(BankIdentity.SortCode);

        var mine = await owner.Client.GetFromJsonAsync<AccountResponse[]>("/api/accounts/mine", TestContext.Current.CancellationToken);
        mine!.Should().ContainSingle(a => a.Id == opened.Id).Which.Iban.Should().Be(opened.Iban);

        var lookup = await payer.Client.GetFromJsonAsync<LookupResponse>(
            $"/api/accounts/lookup?iban={Uri.EscapeDataString(iban.ToDisplayString().ToLowerInvariant())}",
            TestContext.Current.CancellationToken);

        lookup!.AccountId.Should().Be(opened.Id);
        lookup.Iban.Should().Be(opened.Iban);
    }

    [Fact]
    public async Task Lookup_ValidIbanOfAnotherBank_IsNotFound()
    {
        var payer = await fixture.CreateAuthenticatedClientAsync($"iban-foreign-{Guid.NewGuid():N}@example.com", "Password123!");

        using var response = await payer.Client.GetAsync(
            new Uri("/api/accounts/lookup?iban=PL61109010140000071219812874", UriKind.Relative),
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(TestContext.Current.CancellationToken);
        problem!.Title.Should().Be("account.not_found");
    }

    private sealed record AccountResponse(
        [property: JsonPropertyName("id")] Guid Id,
        [property: JsonPropertyName("iban")] string Iban);

    private sealed record LookupResponse(
        [property: JsonPropertyName("accountId")] Guid AccountId,
        [property: JsonPropertyName("iban")] string Iban);

    private sealed record ProblemResponse([property: JsonPropertyName("title")] string Title);
}
