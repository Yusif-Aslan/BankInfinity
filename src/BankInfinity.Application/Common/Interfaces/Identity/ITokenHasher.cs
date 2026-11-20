// src/BankInfinity.Application/Common/Interfaces/Identity/ITokenHasher.cs
namespace BankInfinity.Application.Common.Interfaces.Identity;

/// <summary>SHA-256 hashing for refresh tokens — raw token values are never persisted.</summary>
public interface ITokenHasher
{
    string Hash(string rawToken);
}