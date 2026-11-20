// src/BankInfinity.Api/Contracts/Auth/ResetPasswordRequest.cs
namespace BankInfinity.Api.Contracts.Auth;

public sealed record ResetPasswordRequest(string Token, string NewPassword);
