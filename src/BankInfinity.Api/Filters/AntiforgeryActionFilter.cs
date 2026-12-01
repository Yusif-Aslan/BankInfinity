// src/BankInfinity.Api/Filters/AntiforgeryActionFilter.cs
using BankInfinity.Application.Common.Models;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace BankInfinity.Api.Filters;

/// <summary>
/// CSRF protection alongside cookie auth. Clients first call
/// GET /api/auth/csrf-token (which also issues the antiforgery cookie) and then send the
/// returned token back on every state-changing request via the configured header.
/// </summary>
public sealed class AntiforgeryActionFilter(IAntiforgery antiforgery) : IAsyncActionFilter
{
    private static readonly HashSet<string> SafeMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Get, HttpMethods.Head, HttpMethods.Options, HttpMethods.Trace
    };

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!SafeMethods.Contains(context.HttpContext.Request.Method))
        {
            try
            {
                await antiforgery.ValidateRequestAsync(context.HttpContext).ConfigureAwait(false);
            }
            catch (AntiforgeryValidationException)
            {
                context.Result = new ObjectResult(new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = ErrorCodes.Common.CsrfValidationFailed,
                    Detail = "Missing or invalid CSRF token."
                })
                {
                    StatusCode = StatusCodes.Status403Forbidden
                };

                return;
            }
        }

        await next().ConfigureAwait(false);
    }
}
