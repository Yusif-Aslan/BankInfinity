// src/BankInfinity.Infrastructure/Identity/TokenHasher.cs
using System.Security.Cryptography;
using System.Text;
using BankInfinity.Application.Common.Interfaces.Identity;

namespace BankInfinity.Infrastructure.Identity;

public sealed class TokenHasher : ITokenHasher
{
    public string Hash(string rawToken)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexStringLower(hash);
    }
}
