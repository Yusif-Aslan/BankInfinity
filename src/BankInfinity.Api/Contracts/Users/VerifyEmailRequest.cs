// src/BankInfinity.Api/Contracts/Users/VerifyEmailRequest.cs
namespace BankInfinity.Api.Contracts.Users;

public sealed record VerifyEmailRequest(string Token);
