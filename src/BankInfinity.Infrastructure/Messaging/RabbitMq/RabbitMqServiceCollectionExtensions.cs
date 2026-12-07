// src/BankInfinity.Infrastructure/Messaging/RabbitMq/RabbitMqServiceCollectionExtensions.cs
using BankInfinity.Application.Common.Interfaces.Messaging;
using BankInfinity.Infrastructure.Messaging.Outbox;
using BankInfinity.Infrastructure.Messaging.RabbitMq.Consumers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BankInfinity.Infrastructure.Messaging.RabbitMq;

public static class RabbitMqServiceCollectionExtensions
{
    public static IServiceCollection AddRabbitMqMessaging(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RabbitMqOptions>()
            .Bind(configuration.GetSection(RabbitMqOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<RabbitMqConnectionProvider>();

        // Scoped: writes into the request's DbContext, so events share the business transaction.
        services.AddScoped<IEventPublisher, OutboxEventPublisher>();
        services.AddHostedService<OutboxRelayService>();

        // All inbox-deduped: TransferCompletedEvent (email receipt), UserRegisteredEvent
        // (confirm-email link) and PasswordResetRequestedEvent (reset-password link).
        services.AddHostedService<TransferCompletedConsumer>();
        services.AddHostedService<UserRegisteredConsumer>();
        services.AddHostedService<PasswordResetRequestedConsumer>();

        return services;
    }
}
