// src/BankInfinity.Api/RateLimiting/RateLimitPolicies.cs
namespace BankInfinity.Api.RateLimiting;

public static class RateLimitPolicies
{
    public const string Login = "login";
    public const string Register = "register";
    public const string PasswordReset = "password-reset";
    public const string EmailVerification = "email-verification";
    public const string Lookup = "lookup";
    public const string Assistant = "assistant";
    public const string CardReveal = "card-reveal";
}
