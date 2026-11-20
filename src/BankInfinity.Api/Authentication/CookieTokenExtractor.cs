// src/BankInfinity.Api/Authentication/CookieTokenExtractor.cs
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace BankInfinity.Api.Authentication;

/// <summary>
/// Reads the JWT from the httpOnly access-token cookie instead of the Authorization header —
/// the access token is never exposed to client-side JavaScript.
/// </summary>
public static class CookieTokenExtractor
{
    public static Task ExtractFromCookie(MessageReceivedContext context)
    {
        if (context.Request.Cookies.TryGetValue(AuthCookieNames.AccessToken, out var token) &&
            !string.IsNullOrWhiteSpace(token))
        {
            context.Token = token;
        }

        return Task.CompletedTask;
    }
}
