// src/BankInfinity.Api/Middleware/UnmatchedRouteMiddleware.cs
using BankInfinity.Application.Common.Models;
using Microsoft.AspNetCore.Mvc;

namespace BankInfinity.Api.Middleware;

/// <summary>
/// Handles requests that routing matched to no endpoint: API and health paths get a 404
/// ProblemDetails, client-side routes of the SPA get its index.html.
/// </summary>
/// <remarks>
/// A routing fallback endpoint cannot do this. The SPA fallback answers only GET and HEAD, so for any
/// other method routing turns a path it would match into a 405 before route constraints exclude API
/// paths; an API fallback without that restriction hides the 405 a known API route returns for an
/// unsupported method. Running after routing keeps both: a known route with another method still
/// carries routing's own 405 endpoint here.
/// </remarks>
public sealed class UnmatchedRouteMiddleware(RequestDelegate next, IWebHostEnvironment environment)
{
    private const string SpaIndexFile = "index.html";

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.GetEndpoint() is not null)
        {
            await next(context).ConfigureAwait(false);
            return;
        }

        var path = context.Request.Path;

        if (IsServerPath(path))
        {
            await WriteNotFoundProblemAsync(context).ConfigureAwait(false);
            return;
        }

        var index = environment.WebRootFileProvider.GetFileInfo(SpaIndexFile);

        if (IsClientRouteRequest(context.Request) && index.Exists)
        {
            context.Response.ContentType = "text/html; charset=utf-8";
            await context.Response.SendFileAsync(index, context.RequestAborted).ConfigureAwait(false);
            return;
        }

        await next(context).ConfigureAwait(false);
    }

    private static bool IsServerPath(PathString path) =>
        path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase);

    // A last segment with an extension is a missing static file (an old bundle chunk, say),
    // which must stay a 404 rather than become an HTML page the browser tries to run as script.
    private static bool IsClientRouteRequest(HttpRequest request)
    {
        if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method))
            return false;

        var path = request.Path.Value ?? "/";
        var lastSegment = path[(path.LastIndexOf('/') + 1)..];

        return !lastSegment.Contains('.', StringComparison.Ordinal);
    }

    private static async Task WriteNotFoundProblemAsync(HttpContext context)
    {
        var problemDetails = new ProblemDetails
        {
            Status = StatusCodes.Status404NotFound,
            Title = ErrorCodes.Common.NotFound,
            Detail = "The requested resource does not exist.",
            Instance = context.Request.Path
        };

        context.Response.StatusCode = StatusCodes.Status404NotFound;

        await context.Response
            .WriteAsJsonAsync(problemDetails, options: null, contentType: "application/problem+json", context.RequestAborted)
            .ConfigureAwait(false);
    }
}
