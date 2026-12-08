// src/BankInfinity.Api/Contracts/Auth/LoginRequest.cs
using System.Text;

namespace BankInfinity.Api.Contracts.Auth;

public sealed record LoginRequest(string Email, string Password)
{
    // MVC logs action arguments with ToString at Debug level; the generated one prints the password.
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Email = ").Append(Email).Append(", Password = ***");
        return true;
    }
}
