// src/BankInfinity.Infrastructure/Messaging/RabbitMq/Consumers/TransferCompletedConsumer.cs
using System.Net;
using BankInfinity.Application.Common.Interfaces.Notifications;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Messaging.IntegrationEvents;
using BankInfinity.Domain.ValueObjects;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BankInfinity.Infrastructure.Messaging.RabbitMq.Consumers;

/// <summary>Emails the sender a receipt once a transfer has completed.</summary>
public sealed class TransferCompletedConsumer(
    RabbitMqConnectionProvider connectionProvider,
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<TransferCompletedConsumer> logger)
    : RabbitMqConsumerBase<TransferCompletedEvent>(connectionProvider, options, scopeFactory, logger)
{
    protected override string QueueName => "bankinfinity.notifications.transfer-completed";

    protected override string RoutingKey => "transfer.completed";

    protected override string ConsumerName => nameof(TransferCompletedConsumer);

    protected override async Task HandleAsync(
        IServiceProvider services,
        TransferCompletedEvent integrationEvent,
        CancellationToken cancellationToken)
    {
        var userRepository = services.GetRequiredService<IUserRepository>();
        var emailSender = services.GetRequiredService<IEmailSender>();

        var sender = await userRepository.GetByIdAsync(integrationEvent.SenderUserId, cancellationToken).ConfigureAwait(false);

        if (sender is null)
            return;

        const string subject = "Your BankInfinity transfer receipt";

        var body = $"""
            <p>Hi {WebUtility.HtmlEncode(sender.FullName)},</p>
            <p>You sent {integrationEvent.Amount:N2} {integrationEvent.Currency} from account
            {FormatIban(integrationEvent.SenderIban)} to account {FormatIban(integrationEvent.ReceiverIban)}.</p>
            <p>Description: {WebUtility.HtmlEncode(integrationEvent.Description)}</p>
            <p>Your new balance is {integrationEvent.SenderBalanceAfter:N2} {integrationEvent.Currency}.</p>
            """;

        await emailSender.SendAsync(sender.Email.Value, subject, body, cancellationToken).ConfigureAwait(false);
    }

    // A receipt must still go out for a malformed payload, so fall back to the raw (encoded) value.
    private static string FormatIban(string value) =>
        Iban.TryParse(value, out var iban) ? iban.ToDisplayString() : WebUtility.HtmlEncode(value);
}
