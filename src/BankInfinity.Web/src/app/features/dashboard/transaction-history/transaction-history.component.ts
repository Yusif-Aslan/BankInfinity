import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, effect, inject, signal, untracked } from '@angular/core';
import {
  LucideArrowDownLeft,
  LucideArrowDownToLine,
  LucideArrowUpFromLine,
  LucideArrowUpRight,
  LucideCreditCard,
  LucideReceipt,
  LucideTrendingUp,
} from '@lucide/angular';
import { CREDIT_TRANSACTION_TYPES } from '../../../core/models/enum-display';
import { TransactionType } from '../../../core/models/enums';
import { TransactionDto } from '../../../core/models/transaction.model';
import { CursorPager } from '../../../core/services/cursor-pagination.service';
import { TransactionService } from '../../../core/services/transaction.service';
import { AccountsStore } from '../../../core/state/accounts.store';
import { CategoryBadgeComponent } from '../../../shared/components/category-badge/category-badge.component';
import { SkeletonComponent } from '../../../shared/components/skeleton/skeleton.component';
import { formatCurrencyAmount } from '../../../shared/utils/format-currency';
import { formatIban } from '../../../shared/utils/iban';

@Component({
  selector: 'app-transaction-history',
  standalone: true,
  imports: [
    DatePipe,
    CategoryBadgeComponent,
    SkeletonComponent,
    LucideArrowDownToLine,
    LucideArrowUpFromLine,
    LucideArrowUpRight,
    LucideArrowDownLeft,
    LucideCreditCard,
    LucideTrendingUp,
    LucideReceipt,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './transaction-history.component.html',
})
export class TransactionHistoryComponent {
  private readonly transactionService = inject(TransactionService);
  protected readonly accountsStore = inject(AccountsStore);

  protected readonly TransactionType = TransactionType;
  protected readonly formatIban = formatIban;

  protected readonly selectedAccountId = signal<string | null>(null);
  protected readonly pager = signal<CursorPager<TransactionDto> | null>(null);

  constructor() {
    // Default to the first account once accounts load, without re-triggering every time the
    // accounts list changes for unrelated reasons (e.g. a balance patch from a transfer).
    effect(() => {
      const accounts = this.accountsStore.accounts();
      const alreadySelected = untracked(() => this.selectedAccountId());
      if (!alreadySelected && accounts.length > 0) {
        untracked(() => this.selectAccount(accounts[0].id));
      }
    });
  }

  protected onAccountChange(event: Event): void {
    const accountId = (event.target as HTMLSelectElement).value;
    this.selectAccount(accountId);
  }

  protected loadMore(): void {
    void this.pager()?.loadMore();
  }

  protected formatAmount(transaction: TransactionDto): string {
    const sign = CREDIT_TRANSACTION_TYPES.has(transaction.type) ? '+' : '−';
    return `${sign}${formatCurrencyAmount(transaction.amount, transaction.currency)}`;
  }

  protected isCredit(type: TransactionType): boolean {
    return CREDIT_TRANSACTION_TYPES.has(type);
  }

  private selectAccount(accountId: string): void {
    this.selectedAccountId.set(accountId);
    const newPager = new CursorPager<TransactionDto>((cursor, limit) =>
      this.transactionService.listForAccount(accountId, cursor, limit),
    );
    this.pager.set(newPager);
    void newPager.loadMore();
  }
}
