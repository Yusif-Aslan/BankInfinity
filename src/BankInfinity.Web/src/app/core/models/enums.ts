export enum Currency {
  Usd = 0,
  Eur = 1,
  Gbp = 2,
  Pln = 3,
}

export enum UserRole {
  Customer = 0,
  Admin = 1,
}

// Also functions as the KYC state machine — there is no separate KycStatus enum.
export enum UserStatus {
  PendingEmailVerification = 0,
  PendingKyc = 1,
  Active = 2,
  Suspended = 3,
  Closed = 4,
}

export enum AccountType {
  Checking = 0,
  Savings = 1,
}

export enum AccountStatus {
  Active = 0,
  Frozen = 1,
  Closed = 2,
}

export enum CardStatus {
  Active = 0,
  Frozen = 1,
  Terminated = 2,
}

export enum CardKind {
  Virtual = 0,
}

export enum TransactionType {
  Deposit = 0,
  Withdrawal = 1,
  TransferOut = 2,
  TransferIn = 3,
  CardPurchase = 4,
  InterestAccrual = 5,
  Fee = 6,
}

export enum ExpenseCategory {
  Uncategorized = 0,
  Groceries = 1,
  Dining = 2,
  Transport = 3,
  Utilities = 4,
  Entertainment = 5,
  Healthcare = 6,
  Shopping = 7,
  Travel = 8,
  Education = 9,
  Rent = 10,
  Salary = 11,
  Fees = 12,
  TransferMovement = 13,
  Other = 14,
}
