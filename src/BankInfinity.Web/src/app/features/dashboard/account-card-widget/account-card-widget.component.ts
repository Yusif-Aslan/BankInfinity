import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import {
  LucideCheck,
  LucideCopy,
  LucideCreditCard,
  LucideLandmark,
  LucidePiggyBank,
  LucideSnowflake,
} from '@lucide/angular';
import { firstValueFrom } from 'rxjs';
import { CardService } from '../../../core/services/card.service';
import { ToastService } from '../../../core/services/toast.service';
import { AccountDto } from '../../../core/models/account.model';
import { AccountStatus, AccountType } from '../../../core/models/enums';
import { CardsStore, MAX_CARDS_PER_ACCOUNT } from '../../../core/state/cards.store';
import { UiStore } from '../../../core/state/ui.store';
import { BalanceVisibilityToggleComponent } from '../../../shared/components/balance-visibility-toggle/balance-visibility-toggle.component';
import { maskCardNumber } from '../../../shared/utils/card';
import { formatCurrencyAmount } from '../../../shared/utils/format-currency';
import { formatIban } from '../../../shared/utils/iban';
import { FreezeAccountConfirmComponent } from '../quick-actions/freeze-account-confirm/freeze-account-confirm.component';
import { UnfreezeAccountConfirmComponent } from '../quick-actions/unfreeze-account-confirm/unfreeze-account-confirm.component';

const TYPE_GRADIENT: Record<AccountType, string> = {
  [AccountType.Checking]: 'from-violet-600/50 via-slate-900/20 to-cyan-500/40',
  [AccountType.Savings]: 'from-emerald-600/50 via-slate-900/20 to-cyan-500/40',
};

const TYPE_LABEL: Record<AccountType, string> = {
  [AccountType.Checking]: 'Checking',
  [AccountType.Savings]: 'Savings',
};

const STATUS_LABEL: Partial<Record<AccountStatus, string>> = {
  [AccountStatus.Frozen]: 'Frozen',
  [AccountStatus.Closed]: 'Closed',
};

@Component({
  selector: 'app-account-card-widget',
  standalone: true,
  imports: [LucideLandmark, LucidePiggyBank, LucideSnowflake, LucideCopy, LucideCheck, LucideCreditCard, BalanceVisibilityToggleComponent, FreezeAccountConfirmComponent, UnfreezeAccountConfirmComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './account-card-widget.component.html',
})
export class AccountCardWidgetComponent {
  private readonly uiStore = inject(UiStore);
  private readonly toastService = inject(ToastService);
  private readonly cardService = inject(CardService);
  private readonly cardsStore = inject(CardsStore);

  readonly account = input.required<AccountDto>();

  protected readonly balanceVisible = this.uiStore.balanceVisible;

  protected readonly gradientClass = computed(() => TYPE_GRADIENT[this.account().type]);
  protected readonly typeLabel = computed(() => TYPE_LABEL[this.account().type]);
  protected readonly statusLabel = computed(() => STATUS_LABEL[this.account().status] ?? null);
  protected readonly isSavings = computed(() => this.account().type === AccountType.Savings);
  protected readonly formattedIban = computed(() => formatIban(this.account().iban));
  protected readonly formattedBalance = computed(() =>
    formatCurrencyAmount(this.account().balance, this.account().currency),
  );
  protected readonly canFreeze = computed(() => this.account().status === AccountStatus.Active);
  protected readonly canUnfreeze = computed(() => this.account().status === AccountStatus.Frozen);

  protected readonly confirmFreezeOpen = signal(false);
  protected readonly confirmUnfreezeOpen = signal(false);
  protected readonly copied = signal(false);
  protected readonly issuing = signal(false);

  protected readonly issueReasonId = computed(() => `issue-card-reason-${this.account().id}`);
  // Same rules the backend enforces on issue; shown so the user knows why the action is unavailable.
  protected readonly issueBlockedReason = computed(() => {
    const status = this.account().status;
    if (status === AccountStatus.Frozen) {
      return 'Account is frozen';
    }
    if (status === AccountStatus.Closed) {
      return 'Account is closed';
    }
    const count = this.cardsStore.nonTerminatedCountFor(this.account().id);
    return count >= MAX_CARDS_PER_ACCOUNT ? `Card limit reached (${count}/${MAX_CARDS_PER_ACCOUNT})` : null;
  });

  protected async issueCard(): Promise<void> {
    if (this.issueBlockedReason() !== null) {
      return;
    }

    this.issuing.set(true);
    try {
      const card = await firstValueFrom(this.cardService.issue(this.account().id));
      this.cardsStore.addCard(card);
      this.toastService.success('Card issued', `${maskCardNumber(card.last4)} is ready to use.`);
    } catch {
      // error.interceptor already toasted the failure.
    } finally {
      this.issuing.set(false);
    }
  }

  // Copies the electronic format (no spaces), which every banking app accepts when pasted.
  protected async copyIban(): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.account().iban);
      this.copied.set(true);
      setTimeout(() => this.copied.set(false), 2000);
    } catch {
      this.toastService.info('Your IBAN', this.formattedIban());
    }
  }
}
