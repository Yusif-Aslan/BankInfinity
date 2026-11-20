// src/BankInfinity.Infrastructure/Notifications/EmailTemplates.cs
using System.Net;

namespace BankInfinity.Infrastructure.Notifications;

/// <summary>
/// Email bodies with a clickable call-to-action button plus the raw URL as a fallback (some
/// clients strip styled links). Every interpolated value is HTML-encoded — FullName is user input.
/// </summary>
public static class EmailTemplates
{
    public static string VerifyEmail(string fullName, Uri link) => ActionEmail(
        fullName,
        intro: "Welcome to BankInfinity! Confirm your email address to activate your account.",
        buttonText: "Confirm my email",
        link,
        footer: "This link expires in 24 hours. If you didn't create a BankInfinity account, you can ignore this email.");

    public static string ResetPassword(string fullName, Uri link) => ActionEmail(
        fullName,
        intro: "We received a request to reset your BankInfinity password. Click the button below to choose a new one.",
        buttonText: "Reset my password",
        link,
        footer: "This link expires in 1 hour and can only be used once. If you didn't ask for a reset, ignore this email — your password stays the same.");

    private static string ActionEmail(string fullName, string intro, string buttonText, Uri link, string footer)
    {
        var name = WebUtility.HtmlEncode(fullName);
        var href = WebUtility.HtmlEncode(link.AbsoluteUri);

        return $"""
            <div style="font-family:Arial,Helvetica,sans-serif;font-size:15px;color:#1f2937;line-height:1.5">
              <p>Hi {name},</p>
              <p>{WebUtility.HtmlEncode(intro)}</p>
              <p style="margin:28px 0">
                <a href="{href}" target="_blank" rel="noopener"
                   style="background:#7c3aed;color:#ffffff;text-decoration:none;padding:12px 22px;border-radius:8px;font-weight:600;display:inline-block">
                  {WebUtility.HtmlEncode(buttonText)}
                </a>
              </p>
              <p style="font-size:13px;color:#6b7280">If the button doesn't work, copy and paste this link into your browser:<br>
                <a href="{href}" style="color:#2563eb;word-break:break-all">{href}</a></p>
              <p style="font-size:13px;color:#6b7280">{WebUtility.HtmlEncode(footer)}</p>
            </div>
            """;
    }
}
