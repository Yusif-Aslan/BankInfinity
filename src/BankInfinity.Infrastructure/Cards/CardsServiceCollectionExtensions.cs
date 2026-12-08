// src/BankInfinity.Infrastructure/Cards/CardsServiceCollectionExtensions.cs
using BankInfinity.Application.Common.Interfaces.Cards;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BankInfinity.Infrastructure.Cards;

public static class CardsServiceCollectionExtensions
{
    public static IServiceCollection AddCardsInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<CardsOptions>()
            .Bind(configuration.GetSection(CardsOptions.SectionName))
            .ValidateOnStart();

        services.AddSingleton<IValidateOptions<CardsOptions>, CardsOptionsValidator>();

        services.AddSingleton<ICardNumberGenerator, CardNumberGenerator>();
        services.AddSingleton<ICardDataProtector, AesGcmCardDataProtector>();
        services.AddSingleton<ICardSecurityCodeService, HmacCardSecurityCodeService>();

        return services;
    }
}
