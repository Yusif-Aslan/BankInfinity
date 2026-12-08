// src/BankInfinity.Api/Contracts/Cards/RevealCardRequest.cs
namespace BankInfinity.Api.Contracts.Cards;

public sealed record RevealCardRequest(string Password)
{
    // MVC logs action arguments with ToString at Debug level; the generated one prints the password.
    public override string ToString() => $"{nameof(RevealCardRequest)} {{ Password = *** }}";
}
