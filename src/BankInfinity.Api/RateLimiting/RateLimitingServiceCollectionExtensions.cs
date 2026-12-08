// src/BankInfinity.Api/RateLimiting/RateLimitingServiceCollectionExtensions.cs
using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Threading.RateLimiting;
using BankInfinity.Api.Controllers;
using BankInfinity.Application.Common.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace BankInfinity.Api.RateLimiting;

public static class RateLimitingServiceCollectionExtensions
{
    private const string LoggerCategory = "BankInfinity.Api.RateLimiting";

    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RateLimitingOptions>()
            .Bind(configuration.GetSection(RateLimitingOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = WriteRejectionAsync;

            options.AddPolicy(RateLimitPolicies.Login, context =>
                FixedWindowPerIp(context, "login", o => (o.LoginPermitLimit, o.LoginWindow)));

            options.AddPolicy(RateLimitPolicies.Register, context =>
                FixedWindowPerIp(context, "register", o => (o.RegisterPermitLimit, o.RegisterWindow)));

            // One policy, two budgets: requesting reset emails is far cheaper to abuse than
            // redeeming a token, so it gets the tighter limit.
            options.AddPolicy(RateLimitPolicies.PasswordReset, context =>
                IsAction(context, nameof(AuthController.ForgotPassword))
                    ? FixedWindowPerIp(context, "forgot-password", o => (o.ForgotPasswordPermitLimit, o.ForgotPasswordWindow))
                    : FixedWindowPerIp(context, "reset-password", o => (o.ResetPasswordPermitLimit, o.ResetPasswordWindow)));

            options.AddPolicy(RateLimitPolicies.EmailVerification, context =>
                FixedWindowPerIp(context, "email-verification", o => (o.EmailVerificationPermitLimit, o.EmailVerificationWindow)));

            options.AddPolicy(RateLimitPolicies.Lookup, context =>
                FixedWindowPerUser(context, "lookup", o => (o.LookupPermitLimit, o.LookupWindow)));

            options.AddPolicy(RateLimitPolicies.Assistant, context =>
                FixedWindowPerUser(context, "assistant", o => (o.AssistantPermitLimit, o.AssistantWindow)));

            // Every attempt spends the budget, wrong passwords included, so the step-up password
            // cannot be guessed through this endpoint faster than the window allows.
            options.AddPolicy(RateLimitPolicies.CardReveal, context =>
                FixedWindowPerUser(context, "card-reveal", o => (o.CardRevealPermitLimit, o.CardRevealWindow)));

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(GlobalPartition);
        });

        return services;
    }

    private static RateLimitPartition<string> FixedWindowPerIp(
        HttpContext context,
        string budget,
        Func<RateLimitingOptions, (int PermitLimit, TimeSpan Window)> selectLimit) =>
        FixedWindow(context, $"{budget}:ip:{ClientIp(context)}", selectLimit);

    private static RateLimitPartition<string> FixedWindowPerUser(
        HttpContext context,
        string budget,
        Func<RateLimitingOptions, (int PermitLimit, TimeSpan Window)> selectLimit)
    {
        var userId = context.User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        var key = userId is null ? $"{budget}:ip:{ClientIp(context)}" : $"{budget}:user:{userId}";

        return FixedWindow(context, key, selectLimit);
    }

    private static RateLimitPartition<string> FixedWindow(
        HttpContext context,
        string partitionKey,
        Func<RateLimitingOptions, (int PermitLimit, TimeSpan Window)> selectLimit)
    {
        var (permitLimit, window) = selectLimit(GetOptions(context));

        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitLimit,
            Window = window,
            QueueLimit = 0,
            AutoReplenishment = true
        });
    }

    /// <summary>
    /// Per-user token bucket for authenticated requests to endpoints without a policy of their own.
    /// Anonymous requests (health checks, CSRF token, refresh) are not limited here.
    /// </summary>
    private static RateLimitPartition<string> GlobalPartition(HttpContext context)
    {
        var userId = context.User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        var hasOwnPolicy = context.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>() is not null;

        if (userId is null || hasOwnPolicy)
            return RateLimitPartition.GetNoLimiter(string.Empty);

        var options = GetOptions(context);

        return RateLimitPartition.GetTokenBucketLimiter($"global:user:{userId}", _ => new TokenBucketRateLimiterOptions
        {
            TokenLimit = options.GlobalTokenLimit,
            TokensPerPeriod = options.GlobalTokensPerPeriod,
            ReplenishmentPeriod = options.GlobalReplenishmentPeriod,
            QueueLimit = 0,
            AutoReplenishment = true
        });
    }

    private static async ValueTask WriteRejectionAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        var httpContext = context.HttpContext;

        int? retryAfterSeconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
            ? Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds))
            : null;

        if (retryAfterSeconds is { } seconds)
            httpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);

        httpContext.RequestServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger(LoggerCategory)
            .LogWarning(
                "Rate limit rejected {Method} {Path} from {RemoteIp}",
                httpContext.Request.Method,
                httpContext.Request.Path,
                ClientIp(httpContext));

        var problemDetails = new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title = ErrorCodes.Common.RateLimited,
            Detail = retryAfterSeconds is { } wait
                ? $"Too many requests. Try again in {wait} seconds."
                : "Too many requests. Try again later."
        };

        await httpContext.Response
            .WriteAsJsonAsync(problemDetails, options: null, contentType: "application/problem+json", cancellationToken)
            .ConfigureAwait(false);
    }

    private static bool IsAction(HttpContext context, string actionName) =>
        context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>()?.ActionName == actionName;

    // Already the original client address: UseForwardedHeaders runs first in the pipeline.
    private static string ClientIp(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static RateLimitingOptions GetOptions(HttpContext context) =>
        context.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value;
}
