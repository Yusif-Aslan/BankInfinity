// src/BankInfinity.Api/Contracts/Auth/ResetPasswordRequest.cs
namespace BankInfinity.Api.Contracts.Auth;

public sealed record ResetPasswordRequest(string Token, string NewPassword)
{
    // MVC logs action arguments with ToString at Debug level; the generated one prints both secrets.
    public override string ToString() => $"{nameof(ResetPasswordRequest)} {{ Token = ***, NewPassword = *** }}";
}
