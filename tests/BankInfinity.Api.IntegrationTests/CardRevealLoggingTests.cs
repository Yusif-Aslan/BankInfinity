// tests/BankInfinity.Api.IntegrationTests/CardRevealLoggingTests.cs
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using BankInfinity.Api.IntegrationTests.TestSupport;
using BankInfinity.Application.Common.Interfaces.Cards;
using BankInfinity.Domain.ValueObjects;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Serilog.Core;

namespace BankInfinity.Api.IntegrationTests;

[Collection(nameof(IntegrationTestCollection))]
public class CardRevealLoggingTests(IntegrationTestFixture fixture)
{
    private const string Password = "Reveal-Log-Password-7c1e!";
    private const string WrongPassword = "Reveal-Log-Wrong-Password-93ab!";

    // A three-digit code could coincide with a status code or a duration in an unrelated log line;
    // a unique value makes "absent from the logs" a precise assertion.
    private static readonly string SecurityCode = $"cvv-{Guid.NewGuid():N}";

    [Fact]
    public async Task Reveal_NeverWritesTheCardNumberSecurityCodeOrPasswordToLogs()
    {
        var sink = new CapturingLogEventSink();
        await using var host = CreateHostCapturingLogs(sink);

        var auth = await fixture.CreateAuthenticatedClientAsync(host, $"reveal-log-{Guid.NewGuid():N}@example.com", Password);
        var accountId = await AccountSeeding.SeedFundedAccountAsync(fixture, auth.UserId, 0m);
        var cardId = await CardSeeding.IssueAsync(auth, accountId);

        using (var denied = await RevealAsync(auth, cardId, WrongPassword))
            denied.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var revealed = await RevealAsync(auth, cardId, Password);
        revealed.StatusCode.Should().Be(HttpStatusCode.OK);
        var card = await revealed.Content.ReadFromJsonAsync<RevealedCard>(TestContext.Current.CancellationToken);

        card!.Cvv.Should().Be(SecurityCode);
        card.Pan.Should().MatchRegex("^[0-9]{16}$");

        // The sink really is wired in: both reveal requests and their pipeline were logged.
        sink.Events.Count(e => e.Contains($"/api/cards/{cardId}/reveal", StringComparison.Ordinal)).Should().BeGreaterThanOrEqualTo(2);
        sink.Events.Should().Contain(e => e.Contains("RevealCardCommand", StringComparison.Ordinal));

        sink.Events.Should().NotContain(e => e.Contains(card.Pan, StringComparison.Ordinal));
        sink.Events.Should().NotContain(e => e.Contains(card.Cvv, StringComparison.Ordinal));
        sink.Events.Should().NotContain(e => e.Contains(Password, StringComparison.Ordinal));
        sink.Events.Should().NotContain(e => e.Contains(WrongPassword, StringComparison.Ordinal));
    }

    private WebApplicationFactory<Program> CreateHostCapturingLogs(CapturingLogEventSink sink) =>
        fixture.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Serilog:MinimumLevel:Default"] = "Verbose"
                }));

            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<ILogEventSink>(sink);
                services.RemoveAll<ICardSecurityCodeService>();
                services.AddSingleton<ICardSecurityCodeService>(new FixedSecurityCodeService(SecurityCode));
            });
        });

    private static async Task<HttpResponseMessage> RevealAsync(AuthenticatedClient auth, Guid cardId, string password)
    {
        using var request = auth.CreatePost($"/api/cards/{cardId}/reveal", new { password });
        return await auth.Client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private sealed class FixedSecurityCodeService(string securityCode) : ICardSecurityCodeService
    {
        public string DeriveSecurityCode(CardNumber cardNumber, int expiryMonth, int expiryYear) => securityCode;
    }

    private sealed record RevealedCard(
        [property: JsonPropertyName("pan")] string Pan,
        [property: JsonPropertyName("cvv")] string Cvv);
}
