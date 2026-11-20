import { Currency } from './enums';

export interface TransferFundsRequest {
  senderAccountId: string;
  receiverAccountId: string;
  amount: number;
  description: string;
  // Idempotency-Key is a request header, not a body field — added by the service call site.
}

export interface TransferResultDto {
  transferGroupId: string;
  senderTransactionId: string;
  receiverTransactionId: string;
  senderAccountId: string;
  receiverAccountId: string;
  amount: number;
  currency: Currency;
  senderBalanceAfter: number;
  completedAtUtc: string;
}
