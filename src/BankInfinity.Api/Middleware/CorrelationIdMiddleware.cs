// src/BankInfinity.Api/Middleware/CorrelationIdMiddleware.cs
using BankInfinity.Application.Common.Constants;
using Serilog.Context;

namespace BankInfinity.Api.Middleware;

/// <summary>
/// Reads/emits X-Correlation-ID and pushes it into both HttpContext.Items (read by
/// ICorrelationIdAccessor) and the Serilog LogContext, so a transfer and its downstream
/// RabbitMQ consumers share one traceable id.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers.TryGetValue(CorrelationIdDefaults.HeaderName, out var headerValue)
                             && !string.IsNullOrWhiteSpace(headerValue)
            ? headerValue.ToString()
            : Guid.CreateVersion7().ToString();

        context.Items[CorrelationIdDefaults.HttpContextItemKey] = correlationId;
        context.Response.Headers[CorrelationIdDefaults.HeaderName] = correlationId;

        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await next(context).ConfigureAwait(false);
        }
    }
}
