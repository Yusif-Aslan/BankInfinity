// src/BankInfinity.Infrastructure/Messaging/RabbitMq/Consumers/PasswordResetRequestedConsumer.cs
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Notifications;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Messaging.IntegrationEvents;
using BankInfinity.Domain.Enums;
using BankInfinity.Infrastructure.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BankInfinity.Infrastructure.Messaging.RabbitMq.Consumers;

/// <summary>
/// Emails the user a one-click link to the reset-password page. The token is generated here,
/// right before sending and signed over the current password hash, so it never sits in the
/// outbox table and stops validating as soon as the password changes.
/// </summary>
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
        var consumerLogger = services.GetRequiredService<ILogger<PasswordResetRequestedConsumer>>();
        var dateTimeProvider = services.GetRequiredService<IDateTimeProvider>();

        if (integrationEvent.ExpiresAtUtc <= dateTimeProvider.UtcNow)
        {
            consumerLogger.LogWarning(
                "Password reset email for user {UserId} not sent: the link expired at {ExpiresAtUtc} before delivery",
                integrationEvent.UserId,
                integrationEvent.ExpiresAtUtc);
            return;
        }

        var userRepository = services.GetRequiredService<IUserRepository>();
        var user = await userRepository.GetByIdAsync(integrationEvent.UserId, cancellationToken).ConfigureAwait(false);

        if (user is null || user.Status == UserStatus.Closed)
        {
            consumerLogger.LogWarning(
                "Password reset email not sent: user {UserId} does not exist or is closed",
                integrationEvent.UserId);
            return;
        }

        var tokenService = services.GetRequiredService<IPasswordResetTokenService>();
        var emailSender = services.GetRequiredService<IEmailSender>();
        var links = services.GetRequiredService<FrontendLinkBuilder>();

        var resetToken = tokenService.GenerateToken(user.Id, user.PasswordHash, integrationEvent.ExpiresAtUtc);

        var body = EmailTemplates.ResetPassword(
            integrationEvent.FullName,
            links.ResetPassword(resetToken));

        await emailSender
            .SendAsync(integrationEvent.Email, "Reset your BankInfinity password", body, cancellationToken)
            .ConfigureAwait(false);
    }
}
