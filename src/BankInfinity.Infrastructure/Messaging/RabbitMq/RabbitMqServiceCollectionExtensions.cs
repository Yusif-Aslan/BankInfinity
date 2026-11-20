// src/BankInfinity.Infrastructure/Messaging/RabbitMq/RabbitMqServiceCollectionExtensions.cs
using BankInfinity.Application.Common.Interfaces.Messaging;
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
        services.AddSingleton<IEventPublisher, RabbitMqEventPublisher>();

        // All inbox-deduped: TransferCompletedEvent (email receipt), UserRegisteredEvent
        // (confirm-email link) and PasswordResetRequestedEvent (reset-password link).
        services.AddHostedService<TransferCompletedConsumer>();
        services.AddHostedService<UserRegisteredConsumer>();
        services.AddHostedService<PasswordResetRequestedConsumer>();

        return services;
    }
}
