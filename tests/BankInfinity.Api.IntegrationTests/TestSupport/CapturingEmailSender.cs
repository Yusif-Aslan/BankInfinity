// tests/BankInfinity.Api.IntegrationTests/TestSupport/CapturingEmailSender.cs
using System.Collections.Concurrent;
using BankInfinity.Application.Common.Interfaces.Notifications;

namespace BankInfinity.Api.IntegrationTests.TestSupport;

/// <summary>Records every email instead of sending it; tests filter by recipient because the host is shared.</summary>
public sealed class CapturingEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<SentEmail> _sentEmails = new();

    public Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken cancellationToken = default)
    {
        _sentEmails.Enqueue(new SentEmail(toEmail, subject, htmlBody));
        return Task.CompletedTask;
    }

    public IReadOnlyList<SentEmail> SentTo(string email) =>
        _sentEmails.Where(e => string.Equals(e.ToEmail, email, StringComparison.OrdinalIgnoreCase)).ToList();
}

public sealed record SentEmail(string ToEmail, string Subject, string HtmlBody);
