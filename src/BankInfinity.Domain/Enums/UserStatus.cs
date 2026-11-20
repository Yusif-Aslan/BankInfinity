// src/BankInfinity.Domain/Enums/UserStatus.cs
namespace BankInfinity.Domain.Enums;

/// <summary>Onboarding state machine: PendingEmailVerification -> PendingKyc -> Active, plus Suspended/Closed.</summary>
public enum UserStatus
{
    PendingEmailVerification = 0,
    PendingKyc = 1,
    Active = 2,
    Suspended = 3,
    Closed = 4
}
