// src/BankInfinity.Infrastructure/Messaging/RabbitMq/Consumers/UserRegisteredConsumer.cs
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Notifications;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Messaging.IntegrationEvents;
using BankInfinity.Infrastructure.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BankInfinity.Infrastructure.Messaging.RabbitMq.Consumers;

/// <summary>
/// Emails the newly registered user a one-click email-confirmation link. The token is generated
/// here, right before sending, so it never sits in the outbox table.
/// </summary>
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
        var consumerLogger = services.GetRequiredService<ILogger<UserRegisteredConsumer>>();
        var dateTimeProvider = services.GetRequiredService<IDateTimeProvider>();

        if (integrationEvent.ExpiresAtUtc <= dateTimeProvider.UtcNow)
        {
            consumerLogger.LogWarning(
                "Verification email for user {UserId} not sent: the link expired at {ExpiresAtUtc} before delivery",
                integrationEvent.UserId,
                integrationEvent.ExpiresAtUtc);
            return;
        }

        var userRepository = services.GetRequiredService<IUserRepository>();
        var user = await userRepository.GetByIdAsync(integrationEvent.UserId, cancellationToken).ConfigureAwait(false);

        if (user is null)
        {
            consumerLogger.LogWarning("Verification email not sent: user {UserId} does not exist", integrationEvent.UserId);
            return;
        }

        var tokenService = services.GetRequiredService<IEmailVerificationTokenService>();
        var emailSender = services.GetRequiredService<IEmailSender>();
        var links = services.GetRequiredService<FrontendLinkBuilder>();

        var verificationToken = tokenService.GenerateToken(user.Id, integrationEvent.ExpiresAtUtc);

        var body = EmailTemplates.VerifyEmail(
            integrationEvent.FullName,
            links.VerifyEmail(verificationToken));

        await emailSender
            .SendAsync(integrationEvent.Email, "Confirm your BankInfinity email", body, cancellationToken)
            .ConfigureAwait(false);
    }
}
