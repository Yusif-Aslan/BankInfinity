// tests/BankInfinity.Api.IntegrationTests/OutboxTests.cs
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using BankInfinity.Api.IntegrationTests.TestSupport;
using BankInfinity.Application.Common.Constants;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Messaging;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Messaging.IntegrationEvents;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.ValueObjects;
using BankInfinity.Infrastructure.Messaging.Outbox;
using BankInfinity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BankInfinity.Api.IntegrationTests;

/// <summary>
/// Events are stored in the business transaction and relayed to RabbitMQ afterwards. The host and
/// database are shared with the rest of the collection, so every assertion is scoped to the users
/// the test created itself.
/// </summary>
[Collection(nameof(IntegrationTestCollection))]
public class OutboxTests(IntegrationTestFixture fixture)
{
    private const string UserRegisteredType = "user.registered";
    private const string PasswordResetRequestedType = "user.password-reset-requested";

    // Covers the connection provider's own reconnect backoff after the broker comes back.
    private static readonly TimeSpan DeliveryTimeout = TimeSpan.FromMinutes(2);

    private static readonly Regex LinkTokenPattern = new("token=([^\"&<\\s]+)", RegexOptions.Compiled);

    [Fact]
    public async Task Register_WhileBrokerIsDown_KeepsEventInOutboxAndDeliversItOnceBrokerIsBack()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var email = NewEmail("outage");
        Guid userId;
        Guid messageId;

        await fixture.StopRabbitMqAsync(cancellationToken);

        try
        {
            using var response = await PostAnonymousAsync(
                "/api/users/register",
                new { fullName = "Outbox Outage", email, password = "Password123!", acceptTerms = true });

            response.StatusCode.Should().Be(HttpStatusCode.OK);

            userId = await GetUserIdAsync(email);

            var pending = await LoadOutboxMessagesAsync(UserRegisteredType, userId);
            var message = pending.Should().ContainSingle().Subject;
            message.ProcessedAtUtc.Should().BeNull();
            AssertCarriesNoToken(message.Payload);
            messageId = message.Id;
        }
        finally
        {
            await fixture.StartRabbitMqAsync(cancellationToken);
        }

        await WaitUntilProcessedAsync(messageId);
        var sent = await WaitForEmailsAsync(email, expectedCount: 1);

        var token = ExtractLinkToken(sent[0].HtmlBody);

        await using var scope = fixture.Services.CreateAsyncScope();
        var tokenService = scope.ServiceProvider.GetRequiredService<IEmailVerificationTokenService>();

        tokenService.TryValidateToken(token, out var tokenUserId).Should().BeTrue();
        tokenUserId.Should().Be(userId);
    }

    [Fact]
    public async Task SameMessageRelayedTwice_SendsOneEmail()
    {
        var email = NewEmail("duplicate");

        using (var response = await PostAnonymousAsync(
                   "/api/users/register",
                   new { fullName = "Outbox Duplicate", email, password = "Password123!", acceptTerms = true }))
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        var userId = await GetUserIdAsync(email);
        var messageId = (await LoadOutboxMessagesAsync(UserRegisteredType, userId)).Single().Id;

        await WaitUntilProcessedAsync(messageId);
        await WaitForEmailsAsync(email, expectedCount: 1);

        // Relaying the row again republishes it with the same MessageId — exactly what happens when
        // a relay publishes and then crashes before committing ProcessedAtUtc.
        await MarkUnprocessedAsync(messageId);
        await WaitUntilProcessedAsync(messageId);

        // The consumer handles one delivery at a time in queue order, so once a later message's
        // email has arrived, the redelivery has been consumed as well.
        var laterEmail = NewEmail("duplicate-later");

        using (var response = await PostAnonymousAsync(
                   "/api/users/register",
                   new { fullName = "Outbox Later", email = laterEmail, password = "Password123!", acceptTerms = true }))
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        await WaitForEmailsAsync(laterEmail, expectedCount: 1);

        fixture.EmailSender.SentTo(email).Should().ContainSingle();
    }

    [Fact]
    public async Task EventPublishedInRolledBackTransaction_LeavesNoOutboxRow()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        var integrationEvent = new UserRegisteredEvent
        {
            CorrelationId = "outbox-rollback",
            UserId = Guid.CreateVersion7(),
            Email = NewEmail("rollback"),
            FullName = "Outbox Rollback",
            ExpiresAtUtc = DateTime.UtcNow.AddHours(24)
        };

        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var eventPublisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();

            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);

            await eventPublisher.PublishAsync(integrationEvent, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            await transaction.RollbackAsync(cancellationToken);
        }

        await using var verifyScope = fixture.Services.CreateAsyncScope();
        var dbContext = verifyScope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();

        (await dbContext.OutboxMessages.AnyAsync(m => m.Id == integrationEvent.EventId, cancellationToken))
            .Should().BeFalse();
    }

    [Fact]
    public async Task ForgotPassword_SendsResetLinkSignedOverTheCurrentPasswordHash()
    {
        var email = NewEmail("reset");
        var userId = await SeedActiveUserAsync(email);

        using (var response = await PostAnonymousAsync("/api/auth/forgot-password", new { email }))
        {
            response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        var message = (await LoadOutboxMessagesAsync(PasswordResetRequestedType, userId)).Should().ContainSingle().Subject;
        AssertCarriesNoToken(message.Payload);

        var sent = await WaitForEmailsAsync(email, expectedCount: 1);
        var token = ExtractLinkToken(sent[0].HtmlBody);

        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();
        var tokenService = scope.ServiceProvider.GetRequiredService<IPasswordResetTokenService>();

        var user = await dbContext.Users.AsNoTracking().SingleAsync(u => u.Id == userId, TestContext.Current.CancellationToken);

        tokenService.IsValid(token, userId, user.PasswordHash).Should().BeTrue();
        tokenService.IsValid(token, userId, "a-different-password-hash").Should().BeFalse();
    }

    private static string NewEmail(string prefix) => $"outbox-{prefix}-{Guid.NewGuid():N}@example.com";

    private static void AssertCarriesNoToken(string payload)
    {
        using var document = JsonDocument.Parse(payload);
        var propertyNames = document.RootElement.EnumerateObject().Select(p => p.Name).ToList();

        propertyNames.Should().Contain("expiresAtUtc");
        propertyNames.Should().NotContain(name =>
            name.Contains("token", StringComparison.OrdinalIgnoreCase) || name.Contains("code", StringComparison.OrdinalIgnoreCase));
    }

    private static string ExtractLinkToken(string htmlBody)
    {
        var match = LinkTokenPattern.Match(htmlBody);
        match.Success.Should().BeTrue("the email must contain a link with a token");

        return Uri.UnescapeDataString(WebUtility.HtmlDecode(match.Groups[1].Value));
    }

    private async Task<HttpResponseMessage> PostAnonymousAsync(string url, object body)
    {
        using var client = fixture.CreateClient();
        var csrfToken = await IntegrationTestFixture.FetchCsrfTokenAsync(client);

        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Add("X-CSRF-TOKEN", csrfToken);

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<Guid> SeedActiveUserAsync(string email)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        var user = User.Register("Outbox Reset", EmailAddress.Create(email), passwordHasher.Hash("Password123!"), TermsOfService.CurrentVersion, DateTime.UtcNow);
        user.VerifyEmail();
        user.ApproveKyc();

        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        return user.Id;
    }

    private async Task<Guid> GetUserIdAsync(string email)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();

        return await dbContext.Users
            .Where(u => u.Email.Value == email)
            .Select(u => u.Id)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<List<OutboxMessage>> LoadOutboxMessagesAsync(string type, Guid userId)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();

        var messages = await dbContext.OutboxMessages
            .AsNoTracking()
            .Where(m => m.Type == type)
            .ToListAsync(TestContext.Current.CancellationToken);

        return messages.Where(m => ReadUserId(m.Payload) == userId).ToList();
    }

    private static Guid ReadUserId(string payload)
    {
        using var document = JsonDocument.Parse(payload);
        return document.RootElement.GetProperty("userId").GetGuid();
    }

    private async Task MarkUnprocessedAsync(Guid messageId)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();

        await dbContext.OutboxMessages
            .Where(m => m.Id == messageId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(m => m.ProcessedAtUtc, (DateTime?)null), TestContext.Current.CancellationToken);
    }

    private async Task WaitUntilProcessedAsync(Guid messageId)
    {
        var deadline = DateTime.UtcNow + DeliveryTimeout;

        while (true)
        {
            await using (var scope = fixture.Services.CreateAsyncScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<BankInfinityDbContext>();

                var processed = await dbContext.OutboxMessages
                    .AnyAsync(m => m.Id == messageId && m.ProcessedAtUtc != null, TestContext.Current.CancellationToken);

                if (processed)
                    return;
            }

            DateTime.UtcNow.Should().BeBefore(deadline, "outbox message {0} must be relayed", messageId);
            await Task.Delay(TimeSpan.FromMilliseconds(500), TestContext.Current.CancellationToken);
        }
    }

    private async Task<IReadOnlyList<SentEmail>> WaitForEmailsAsync(string email, int expectedCount)
    {
        var deadline = DateTime.UtcNow + DeliveryTimeout;

        while (true)
        {
            var sent = fixture.EmailSender.SentTo(email);

            if (sent.Count >= expectedCount)
                return sent;

            DateTime.UtcNow.Should().BeBefore(deadline, "{0} email(s) to {1} must be sent", expectedCount, email);
            await Task.Delay(TimeSpan.FromMilliseconds(500), TestContext.Current.CancellationToken);
        }
    }
}
