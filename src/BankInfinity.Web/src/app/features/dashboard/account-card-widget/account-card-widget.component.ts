import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { LucideCheck, LucideCopy, LucideLandmark, LucidePiggyBank, LucideSnowflake } from '@lucide/angular';
import { ToastService } from '../../../core/services/toast.service';
import { AccountDto } from '../../../core/models/account.model';
import { AccountStatus, AccountType } from '../../../core/models/enums';
import { UiStore } from '../../../core/state/ui.store';
import { BalanceVisibilityToggleComponent } from '../../../shared/components/balance-visibility-toggle/balance-visibility-toggle.component';
import { formatCurrencyAmount, maskAccountNumber } from '../../../shared/utils/format-currency';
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
  imports: [LucideLandmark, LucidePiggyBank, LucideSnowflake, LucideCopy, LucideCheck, BalanceVisibilityToggleComponent, FreezeAccountConfirmComponent, UnfreezeAccountConfirmComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './account-card-widget.component.html',
})
export class AccountCardWidgetComponent {
  private readonly uiStore = inject(UiStore);
  private readonly toastService = inject(ToastService);

  readonly account = input.required<AccountDto>();

  protected readonly balanceVisible = this.uiStore.balanceVisible;

  protected readonly gradientClass = computed(() => TYPE_GRADIENT[this.account().type]);
  protected readonly typeLabel = computed(() => TYPE_LABEL[this.account().type]);
  protected readonly statusLabel = computed(() => STATUS_LABEL[this.account().status] ?? null);
  protected readonly isSavings = computed(() => this.account().type === AccountType.Savings);
  protected readonly maskedNumber = computed(() => maskAccountNumber(this.account().accountNumber));
  protected readonly formattedBalance = computed(() =>
    formatCurrencyAmount(this.account().balance, this.account().currency),
  );
  protected readonly canFreeze = computed(() => this.account().status === AccountStatus.Active);
  protected readonly canUnfreeze = computed(() => this.account().status === AccountStatus.Frozen);

  protected readonly confirmFreezeOpen = signal(false);
  protected readonly confirmUnfreezeOpen = signal(false);
  protected readonly copied = signal(false);

  // The card masks the number; this is how a customer gets the full one to share for transfers.
  protected async copyNumber(): Promise<void> {
    const number = this.account().accountNumber;
    try {
      await navigator.clipboard.writeText(number);
      this.copied.set(true);
      setTimeout(() => this.copied.set(false), 2000);
    } catch {
      this.toastService.info('Your account number', number);
    }
  }
}
