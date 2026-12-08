// src/BankInfinity.Application/Features/Cards/Dtos/RevealedCardDto.cs
using System.Text;

namespace BankInfinity.Application.Features.Cards.Dtos;

/// <summary>The full card details, returned once per successful step-up and never stored or cached.</summary>
public sealed record RevealedCardDto(string Pan, string Cvv, int ExpiryMonth, int ExpiryYear)
{
    // The compiler-generated record ToString would print the number and code in clear.
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Pan = ***, Cvv = ***, ExpiryMonth = ").Append(ExpiryMonth).Append(", ExpiryYear = ").Append(ExpiryYear);
        return true;
    }
}
