// src/BankInfinity.Infrastructure/Categorization/CategorizationServiceCollectionExtensions.cs
using BankInfinity.Application.Common.Interfaces.Categorization;
using Microsoft.Extensions.DependencyInjection;

namespace BankInfinity.Infrastructure.Categorization;

public static class CategorizationServiceCollectionExtensions
{
    public static IServiceCollection AddCategorization(this IServiceCollection services)
    {
        services.AddSingleton<ITransactionCategorizer, RuleBasedTransactionCategorizer>();

        return services;
    }
}
