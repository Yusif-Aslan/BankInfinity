// src/BankInfinity.Infrastructure/Notifications/FrontendLinkBuilder.cs
using Microsoft.Extensions.Options;

namespace BankInfinity.Infrastructure.Notifications;

/// <summary>Builds absolute links to Angular routes for use in emails.</summary>
public sealed class FrontendLinkBuilder(IOptions<FrontendOptions> options)
{
    public const string VerifyEmailPath = "verify-email";
    public const string ResetPasswordPath = "reset-password";

    public Uri VerifyEmail(string token) => Build(VerifyEmailPath, token);

    public Uri ResetPassword(string token) => Build(ResetPasswordPath, token);

    private Uri Build(string path, string token)
    {
        var baseUrl = options.Value.BaseUrl.TrimEnd('/');
        return new Uri($"{baseUrl}/{path}?token={Uri.EscapeDataString(token)}");
    }
}
