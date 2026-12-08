// src/BankInfinity.Api/Contracts/Users/RegisterUserRequest.cs
using System.Text;

namespace BankInfinity.Api.Contracts.Users;

public sealed record RegisterUserRequest(string FullName, string Email, string Password, bool AcceptTerms)
{
    // MVC logs action arguments with ToString at Debug level; the generated one prints the password.
    private bool PrintMembers(StringBuilder builder)
    {
        builder
            .Append("FullName = ").Append(FullName)
            .Append(", Email = ").Append(Email)
            .Append(", Password = ***, AcceptTerms = ").Append(AcceptTerms);
        return true;
    }
}
