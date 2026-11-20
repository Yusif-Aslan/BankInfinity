// src/BankInfinity.Api/Contracts/Auth/LoginRequest.cs
namespace BankInfinity.Api.Contracts.Auth;

public sealed record LoginRequest(string Email, string Password);
