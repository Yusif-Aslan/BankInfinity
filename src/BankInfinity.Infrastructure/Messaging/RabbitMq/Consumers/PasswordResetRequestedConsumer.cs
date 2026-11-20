// src/BankInfinity.Infrastructure/Messaging/RabbitMq/Consumers/PasswordResetRequestedConsumer.cs
using BankInfinity.Application.Common.Interfaces.Notifications;
using BankInfinity.Application.Common.Messaging.IntegrationEvents;
using BankInfinity.Infrastructure.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BankInfinity.Infrastructure.Messaging.RabbitMq.Consumers;

/// <summary>Emails the user a one-click link to the reset-password page.</summary>
public sealed class PasswordResetRequestedConsumer(
    RabbitMqConnectionProvider connectionProvider,
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<PasswordResetRequestedConsumer> logger)
    : RabbitMqConsumerBase<PasswordResetRequestedEvent>(connectionProvider, options, scopeFactory, logger)
{
    protected override string QueueName => "bankinfinity.notifications.password-reset-requested";

    protected override string RoutingKey => "user.password-reset-requested";

    protected override string ConsumerName => nameof(PasswordResetRequestedConsumer);

    protected override async Task HandleAsync(
        IServiceProvider services,
        PasswordResetRequestedEvent integrationEvent,
        CancellationToken cancellationToken)
    {
        var emailSender = services.GetRequiredService<IEmailSender>();
        var links = services.GetRequiredService<FrontendLinkBuilder>();

        var body = EmailTemplates.ResetPassword(
            integrationEvent.FullName,
            links.ResetPassword(integrationEvent.ResetToken));

        await emailSender
            .SendAsync(integrationEvent.Email, "Reset your BankInfinity password", body, cancellationToken)
            .ConfigureAwait(false);
    }
}
