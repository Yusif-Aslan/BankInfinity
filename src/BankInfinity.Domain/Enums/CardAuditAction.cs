// src/BankInfinity.Domain/Enums/CardAuditAction.cs
namespace BankInfinity.Domain.Enums;

public enum CardAuditAction
{
    Revealed = 0,
    RevealDenied = 1,
    Issued = 2,
    Frozen = 3,
    Unfrozen = 4,
    Terminated = 5
}
