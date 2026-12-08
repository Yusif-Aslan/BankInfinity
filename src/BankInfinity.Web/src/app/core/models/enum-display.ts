import { CardStatus, ExpenseCategory, TransactionType, UserRole, UserStatus } from './enums';

export interface EnumDisplayMeta {
  label: string;
  /** lucide-angular icon name, resolved to an icon component by the consuming badge component */
  icon: string;
  colorClass: string;
}

export const EXPENSE_CATEGORY_DISPLAY: Record<ExpenseCategory, EnumDisplayMeta> = {
  [ExpenseCategory.Uncategorized]: { label: 'Uncategorized', icon: 'circle-dashed', colorClass: 'text-slate-400 bg-slate-400/10' },
  [ExpenseCategory.Groceries]: { label: 'Groceries', icon: 'shopping-cart', colorClass: 'text-emerald-400 bg-emerald-400/10' },
  [ExpenseCategory.Dining]: { label: 'Dining', icon: 'utensils', colorClass: 'text-amber-400 bg-amber-400/10' },
  [ExpenseCategory.Transport]: { label: 'Transport', icon: 'car', colorClass: 'text-sky-400 bg-sky-400/10' },
  [ExpenseCategory.Utilities]: { label: 'Utilities', icon: 'plug-zap', colorClass: 'text-yellow-400 bg-yellow-400/10' },
  [ExpenseCategory.Entertainment]: { label: 'Entertainment', icon: 'clapperboard', colorClass: 'text-fuchsia-400 bg-fuchsia-400/10' },
  [ExpenseCategory.Healthcare]: { label: 'Healthcare', icon: 'heart-pulse', colorClass: 'text-rose-400 bg-rose-400/10' },
  [ExpenseCategory.Shopping]: { label: 'Shopping', icon: 'bag', colorClass: 'text-violet-400 bg-violet-400/10' },
  [ExpenseCategory.Travel]: { label: 'Travel', icon: 'plane', colorClass: 'text-cyan-400 bg-cyan-400/10' },
  [ExpenseCategory.Education]: { label: 'Education', icon: 'graduation-cap', colorClass: 'text-blue-400 bg-blue-400/10' },
  [ExpenseCategory.Rent]: { label: 'Rent', icon: 'home', colorClass: 'text-orange-400 bg-orange-400/10' },
  [ExpenseCategory.Salary]: { label: 'Salary', icon: 'banknote', colorClass: 'text-emerald-400 bg-emerald-400/10' },
  [ExpenseCategory.Fees]: { label: 'Fees', icon: 'receipt', colorClass: 'text-red-400 bg-red-400/10' },
  [ExpenseCategory.TransferMovement]: { label: 'Transfer', icon: 'arrow-left-right', colorClass: 'text-indigo-400 bg-indigo-400/10' },
  [ExpenseCategory.Other]: { label: 'Other', icon: 'ellipsis', colorClass: 'text-slate-400 bg-slate-400/10' },
};

export const TRANSACTION_TYPE_DISPLAY: Record<TransactionType, EnumDisplayMeta> = {
  [TransactionType.Deposit]: { label: 'Deposit', icon: 'arrow-down-to-line', colorClass: 'text-emerald-400 bg-emerald-400/10' },
  [TransactionType.Withdrawal]: { label: 'Withdrawal', icon: 'arrow-up-from-line', colorClass: 'text-red-400 bg-red-400/10' },
  [TransactionType.TransferOut]: { label: 'Transfer Out', icon: 'arrow-up-right', colorClass: 'text-orange-400 bg-orange-400/10' },
  [TransactionType.TransferIn]: { label: 'Transfer In', icon: 'arrow-down-left', colorClass: 'text-emerald-400 bg-emerald-400/10' },
  [TransactionType.CardPurchase]: { label: 'Card Purchase', icon: 'credit-card', colorClass: 'text-violet-400 bg-violet-400/10' },
  [TransactionType.InterestAccrual]: { label: 'Interest', icon: 'trending-up', colorClass: 'text-cyan-400 bg-cyan-400/10' },
  [TransactionType.Fee]: { label: 'Fee', icon: 'receipt', colorClass: 'text-red-400 bg-red-400/10' },
};

// Determines the +/- sign and color shown next to a transaction's amount.
export const CREDIT_TRANSACTION_TYPES = new Set<TransactionType>([
  TransactionType.Deposit,
  TransactionType.TransferIn,
  TransactionType.InterestAccrual,
]);

export const USER_ROLE_LABEL: Record<UserRole, string> = {
  [UserRole.Customer]: 'Customer',
  [UserRole.Admin]: 'Admin',
};

// Also the KYC state machine — there is no separate KycStatus enum (see enums.ts).
export const USER_STATUS_DISPLAY: Record<UserStatus, { label: string; colorClass: string }> = {
  [UserStatus.PendingEmailVerification]: { label: 'Pending Email', colorClass: 'text-amber-400 bg-amber-400/10' },
  [UserStatus.PendingKyc]: { label: 'Pending KYC', colorClass: 'text-amber-400 bg-amber-400/10' },
  [UserStatus.Active]: { label: 'Active', colorClass: 'text-emerald-400 bg-emerald-400/10' },
  [UserStatus.Suspended]: { label: 'Suspended', colorClass: 'text-red-400 bg-red-400/10' },
  [UserStatus.Closed]: { label: 'Closed', colorClass: 'text-slate-400 bg-slate-400/10' },
};

export const CARD_STATUS_DISPLAY: Record<CardStatus, { label: string; colorClass: string }> = {
  [CardStatus.Active]: { label: 'Active', colorClass: 'text-emerald-300 bg-black/30' },
  [CardStatus.Frozen]: { label: 'Frozen', colorClass: 'text-sky-300 bg-black/30' },
  [CardStatus.Terminated]: { label: 'Terminated', colorClass: 'text-slate-300 bg-black/30' },
};
