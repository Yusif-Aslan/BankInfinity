// src/BankInfinity.Domain/Enums/TransactionType.cs
namespace BankInfinity.Domain.Enums;

public enum TransactionType
{
    Deposit = 0,
    Withdrawal = 1,
    TransferOut = 2,
    TransferIn = 3,
    CardPurchase = 4,
    InterestAccrual = 5,
    Fee = 6
}
