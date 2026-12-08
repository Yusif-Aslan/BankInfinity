import { Currency, ExpenseCategory, TransactionType } from './enums';

// Idempotency-Key comes from the header; the account is the card's own
export interface CreateCardTransactionRequest {
  cardId: string;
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
  // set only for purchases paid with a card
  cardLast4: string | null;
}
