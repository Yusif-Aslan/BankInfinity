// src/BankInfinity.Infrastructure/Persistence/PersistenceServiceCollectionExtensions.cs
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Infrastructure.Persistence.Interceptors;
using BankInfinity.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace BankInfinity.Infrastructure.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    public static IServiceCollection AddPersistenceInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("Missing 'ConnectionStrings:Postgres' configuration.");

        services.AddSingleton(_ => new NpgsqlDataSourceBuilder(connectionString).Build());

        services.AddSingleton<DispatchDomainEventsInterceptor>();

        services.AddDbContext<BankInfinityDbContext>((sp, options) =>
        {
            var dataSource = sp.GetRequiredService<NpgsqlDataSource>();
            options.UseNpgsql(dataSource);
            options.AddInterceptors(sp.GetRequiredService<DispatchDomainEventsInterceptor>());
        });

        // Antiforgery tokens are protected with this key ring; kept in Postgres so a container
        // restart or a new revision does not invalidate the tokens browsers already hold.
        services.AddDataProtection()
            .SetApplicationName("BankInfinity")
            .PersistKeysToDbContext<BankInfinityDbContext>();

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IAccountRepository, AccountRepository>();
        services.AddScoped<ITransactionRepository, TransactionRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<ICardRepository, CardRepository>();
        services.AddScoped<ICardAuditEventRepository, CardAuditEventRepository>();

        // Stateless — hold only the shared data source, never the request-scoped DbContext,
        // so every call runs on its own independent connection.
        services.AddSingleton<IIdempotencyKeyStore, IdempotencyKeyStore>();
        services.AddSingleton<IProcessedMessageStore, ProcessedMessageStore>();

        return services;
    }
}
