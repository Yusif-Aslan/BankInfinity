// src/BankInfinity.Infrastructure/Ai/Groq/GroqServiceCollectionExtensions.cs
using System.Net;
using System.Net.Http.Headers;
using BankInfinity.Application.Common.Interfaces.Ai;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;

namespace BankInfinity.Infrastructure.Ai.Groq;

public static class GroqServiceCollectionExtensions
{
    public static IServiceCollection AddGroqChatAssistant(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<GroqOptions>()
            .Bind(configuration.GetSection(GroqOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddHttpClient<IChatAssistant, GroqChatAssistant>((sp, client) =>
            {
                var groqOptions = sp.GetRequiredService<IOptions<GroqOptions>>().Value;
                client.BaseAddress = new Uri(groqOptions.BaseUrl);
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", groqOptions.ApiKey);
                client.Timeout = TimeSpan.FromSeconds(groqOptions.TimeoutSeconds);
            })
            .AddResilienceHandler("groq-resilience", builder =>
            {
                builder.AddRetry(new HttpRetryStrategyOptions
                {
                    MaxRetryAttempts = 3,
                    BackoffType = DelayBackoffType.Exponential,
                    UseJitter = true,
                    // Retry 429 and 5xx only — never non-transient 4xx like 400/401. The
                    // standard HTTP retry strategy honours a Retry-After header automatically
                    // when the response carries one.
                    ShouldHandle = args => ValueTask.FromResult(ShouldRetry(args.Outcome))
                });

                builder.AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
                {
                    FailureRatio = 0.5,
                    SamplingDuration = TimeSpan.FromSeconds(30),
                    MinimumThroughput = 5,
                    BreakDuration = TimeSpan.FromSeconds(15)
                });

                builder.AddTimeout(TimeSpan.FromSeconds(20));
            });

        return services;
    }

    private static bool ShouldRetry(Outcome<HttpResponseMessage> outcome)
    {
        if (outcome.Exception is HttpRequestException)
            return true;

        if (outcome.Result is not { } response)
            return false;

        return response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500;
    }
}
