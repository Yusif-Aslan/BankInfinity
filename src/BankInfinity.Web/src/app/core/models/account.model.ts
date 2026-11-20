import { AccountStatus, AccountType, Currency } from './enums';

export interface OpenAccountRequest {
  type: AccountType;
  currency: Currency;
}

export interface AccountDto {
  id: string;
  accountNumber: string;
  type: AccountType;
  balance: number;
  currency: Currency;
  status: AccountStatus;
  overdraftLimit: number;
  createdAtUtc: string;
}

// Payee preview from GET /accounts/lookup — masked holder name, no balance.
export interface AccountLookupDto {
  accountId: string;
  accountNumber: string;
  holderName: string;
  currency: Currency;
}

export interface DepositFundsRequest {
  amount: number;
  description: string;
}

export interface AccountBalanceDto {
  accountId: string;
  balance: number;
  currency: Currency;
  asOfUtc: string;
}
