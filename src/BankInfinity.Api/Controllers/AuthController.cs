// src/BankInfinity.Api/Controllers/AuthController.cs
using BankInfinity.Api.Authentication;
using BankInfinity.Api.Contracts.Auth;
using BankInfinity.Api.Extensions;
using BankInfinity.Api.RateLimiting;
using BankInfinity.Application.Features.Auth.Commands.Login;
using BankInfinity.Application.Features.Auth.Commands.Logout;
using BankInfinity.Application.Features.Auth.Commands.RefreshToken;
using BankInfinity.Application.Features.Auth.Commands.RequestPasswordReset;
using BankInfinity.Application.Features.Auth.Commands.ResetPassword;
using BankInfinity.Application.Features.Auth.Dtos;
using MediatR;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BankInfinity.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(ISender sender, IAntiforgery antiforgery) : ControllerBase
{
    /// <summary>
    /// Issues the CSRF cookie and returns the token value the client must echo back via the
    /// X-CSRF-TOKEN header on every state-changing request.
    /// </summary>
    [HttpGet("csrf-token")]
    [AllowAnonymous]
    public IActionResult GetCsrfToken()
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);
        return Ok(new { token = tokens.RequestToken });
    }

    [HttpPost("login")]
    [EnableRateLimiting(RateLimitPolicies.Login)]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var command = new LoginCommand(request.Email, request.Password, ipAddress);
        var result = await sender.Send(command, cancellationToken).ConfigureAwait(false);

        if (result.IsFailure)
            return result.ToActionResult();

        SetAuthCookies(result.Value!);

        return Ok(new { userId = result.Value!.UserId, role = result.Value.Role });
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        if (!Request.Cookies.TryGetValue(AuthCookieNames.RefreshToken, out var refreshToken) || string.IsNullOrEmpty(refreshToken))
            return Unauthorized();

        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var command = new RefreshTokenCommand(refreshToken, ipAddress);
        var result = await sender.Send(command, cancellationToken).ConfigureAwait(false);

        if (result.IsFailure)
        {
            ClearAuthCookies();
            return result.ToActionResult();
        }

        SetAuthCookies(result.Value!);

        return Ok(new { userId = result.Value!.UserId, role = result.Value.Role });
    }

    /// <summary>Always 204, registered email or not — the response must not reveal which emails exist.</summary>
    [HttpPost("forgot-password")]
    [EnableRateLimiting(RateLimitPolicies.PasswordReset)]
    [AllowAnonymous]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RequestPasswordResetCommand(request.Email), cancellationToken).ConfigureAwait(false);
        return result.ToActionResult();
    }

    [HttpPost("reset-password")]
    [EnableRateLimiting(RateLimitPolicies.PasswordReset)]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        var result = await sender
            .Send(new ResetPasswordCommand(request.Token, request.NewPassword), cancellationToken)
            .ConfigureAwait(false);

        // All of this user's refresh tokens were just revoked; drop this browser's cookies too.
        if (result.IsSuccess)
            ClearAuthCookies();

        return result.ToActionResult();
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        if (Request.Cookies.TryGetValue(AuthCookieNames.RefreshToken, out var refreshToken) && !string.IsNullOrEmpty(refreshToken))
            await sender.Send(new LogoutCommand(refreshToken), cancellationToken).ConfigureAwait(false);

        ClearAuthCookies();

        return NoContent();
    }

    private void SetAuthCookies(AuthResultDto result)
    {
        // Request.IsHttps, not a hard-coded true: this app runs behind a TLS-terminating
        // reverse proxy (Kestrel itself sees plain HTTP), and UseForwardedHeaders() in
        // Program.cs already resolves the original scheme from X-Forwarded-Proto. A hard-coded
        // Secure=true would mark the cookie Secure even when the forwarded scheme is HTTP,
        // and browsers silently refuse to store/resend a Secure cookie over a non-HTTPS
        // response — which would drop these cookies whenever that mismatch occurs.
        var secure = Request.IsHttps;

        Response.Cookies.Append(AuthCookieNames.AccessToken, result.AccessToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = SameSiteMode.Strict,
            Expires = result.AccessTokenExpiresAtUtc,
            Path = "/"
        });

        // Scoped to /api/auth only — the refresh token never needs to be sent on ordinary requests.
        Response.Cookies.Append(AuthCookieNames.RefreshToken, result.RefreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = SameSiteMode.Strict,
            Expires = result.RefreshTokenExpiresAtUtc,
            Path = "/api/auth"
        });
    }

    private void ClearAuthCookies()
    {
        Response.Cookies.Delete(AuthCookieNames.AccessToken, new CookieOptions { Path = "/" });
        Response.Cookies.Delete(AuthCookieNames.RefreshToken, new CookieOptions { Path = "/api/auth" });
    }
}
