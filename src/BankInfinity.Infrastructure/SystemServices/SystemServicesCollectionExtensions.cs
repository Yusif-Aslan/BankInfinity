// src/BankInfinity.Infrastructure/SystemServices/SystemServicesCollectionExtensions.cs
using BankInfinity.Application.Common.Interfaces.System;
using Microsoft.Extensions.DependencyInjection;

namespace BankInfinity.Infrastructure.SystemServices;

public static class SystemServicesCollectionExtensions
{
    public static IServiceCollection AddSystemServices(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
        services.AddScoped<ICorrelationIdAccessor, CorrelationIdAccessor>();

        return services;
    }
}
