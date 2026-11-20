// src/BankInfinity.Infrastructure/Notifications/MailKitEmailSender.cs
using BankInfinity.Application.Common.Exceptions;
using BankInfinity.Application.Common.Interfaces.Notifications;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace BankInfinity.Infrastructure.Notifications;

public sealed class MailKitEmailSender(IOptions<EmailOptions> options, ILogger<MailKitEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken cancellationToken = default)
    {
        var emailOptions = options.Value;

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(emailOptions.FromName, emailOptions.FromAddress));
        message.To.Add(MailboxAddress.Parse(toEmail));
        message.Subject = subject;
        message.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();

        try
        {
            using var client = new SmtpClient();

            await client.ConnectAsync(emailOptions.SmtpHost, emailOptions.SmtpPort, SecureSocketOptions.StartTls, cancellationToken)
                .ConfigureAwait(false);

            await client.AuthenticateAsync(emailOptions.Username, emailOptions.Password, cancellationToken).ConfigureAwait(false);
            await client.SendAsync(message, cancellationToken).ConfigureAwait(false);
            await client.DisconnectAsync(true, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is SmtpCommandException or SmtpProtocolException or System.Net.Sockets.SocketException)
        {
            logger.LogError(ex, "Failed to send email to {ToEmail}", toEmail);
            throw new ExternalServiceException("Smtp", "Failed to send email.", ex);
        }
    }
}
