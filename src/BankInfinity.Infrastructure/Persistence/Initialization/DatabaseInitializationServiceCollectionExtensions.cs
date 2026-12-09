// src/BankInfinity.Infrastructure/Persistence/Initialization/DatabaseInitializationServiceCollectionExtensions.cs
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BankInfinity.Infrastructure.Persistence.Initialization;

public static class DatabaseInitializationServiceCollectionExtensions
{
    public static IServiceCollection AddDatabaseInitialization(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<BootstrapOptions>()
            .Bind(configuration.GetSection(BootstrapOptions.SectionName))
            .ValidateOnStart();

        services.AddSingleton<IValidateOptions<BootstrapOptions>, BootstrapOptionsValidator>();

        services.AddSingleton<DatabaseInitializationState>();
        services.AddSingleton(DatabaseReadinessPolicy.Default);
        services.AddScoped<AdminBootstrapper>();
        services.AddHostedService<DatabaseInitializationService>();

        if (configuration.GetValue<bool>($"{DemoDataOptions.SectionName}:{nameof(DemoDataOptions.Enabled)}"))
            services.AddDemoDataSeeding(configuration);

        return services;
    }

    /// <summary>Registers the demo seeder; the startup initialization runs it whenever it is registered.</summary>
    public static IServiceCollection AddDemoDataSeeding(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<DemoDataOptions>()
            .Bind(configuration.GetSection(DemoDataOptions.SectionName))
            .ValidateOnStart();

        services.AddSingleton<IValidateOptions<DemoDataOptions>, DemoDataOptionsValidator>();
        services.AddScoped<DemoDataSeeder>();

        return services;
    }
}
