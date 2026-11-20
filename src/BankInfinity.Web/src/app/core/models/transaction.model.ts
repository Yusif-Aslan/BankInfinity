import { Currency, ExpenseCategory, TransactionType } from './enums';

// accountId comes from the route, Idempotency-Key from the header
export interface CreateCardTransactionRequest {
  amount: number;
  description: string;
}

export interface TransactionDto {
  id: string;
  accountId: string;
  type: TransactionType;
  amount: number;
  currency: Currency;
  balanceAfter: number;
  description: string;
  category: ExpenseCategory;
  createdAtUtc: string;
}
