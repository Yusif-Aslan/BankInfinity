// src/BankInfinity.Infrastructure/DependencyInjection.cs
using BankInfinity.Infrastructure.Ai.Groq;
using BankInfinity.Infrastructure.Cards;
using BankInfinity.Infrastructure.Categorization;
using BankInfinity.Infrastructure.Identity;
using BankInfinity.Infrastructure.Messaging.RabbitMq;
using BankInfinity.Infrastructure.Notifications;
using BankInfinity.Infrastructure.Persistence;
using BankInfinity.Infrastructure.Persistence.Initialization;
using BankInfinity.Infrastructure.Scheduling;
using BankInfinity.Infrastructure.SystemServices;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BankInfinity.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddPersistenceInfrastructure(configuration);
        services.AddDatabaseInitialization(configuration);
        services.AddSystemServices();
        services.AddIdentityInfrastructure(configuration);
        services.AddNotificationsInfrastructure(configuration);
        services.AddCategorization();
        services.AddCardsInfrastructure(configuration);
        services.AddGroqChatAssistant(configuration);
        services.AddRabbitMqMessaging(configuration);
        services.AddQuartzScheduling(configuration);

        return services;
    }
}
