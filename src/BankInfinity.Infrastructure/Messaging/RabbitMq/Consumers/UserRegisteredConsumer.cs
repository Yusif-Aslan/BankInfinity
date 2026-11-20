// src/BankInfinity.Infrastructure/Messaging/RabbitMq/Consumers/UserRegisteredConsumer.cs
using BankInfinity.Application.Common.Interfaces.Notifications;
using BankInfinity.Application.Common.Messaging.IntegrationEvents;
using BankInfinity.Infrastructure.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BankInfinity.Infrastructure.Messaging.RabbitMq.Consumers;

/// <summary>Emails the newly registered user a one-click email-confirmation link.</summary>
public sealed class UserRegisteredConsumer(
    RabbitMqConnectionProvider connectionProvider,
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<UserRegisteredConsumer> logger)
    : RabbitMqConsumerBase<UserRegisteredEvent>(connectionProvider, options, scopeFactory, logger)
{
    protected override string QueueName => "bankinfinity.notifications.user-registered";

    protected override string RoutingKey => "user.registered";

    protected override string ConsumerName => nameof(UserRegisteredConsumer);

    protected override async Task HandleAsync(
        IServiceProvider services,
        UserRegisteredEvent integrationEvent,
        CancellationToken cancellationToken)
    {
        var emailSender = services.GetRequiredService<IEmailSender>();
        var links = services.GetRequiredService<FrontendLinkBuilder>();

        var body = EmailTemplates.VerifyEmail(
            integrationEvent.FullName,
            links.VerifyEmail(integrationEvent.VerificationCode));

        await emailSender
            .SendAsync(integrationEvent.Email, "Confirm your BankInfinity email", body, cancellationToken)
            .ConfigureAwait(false);
    }
}
