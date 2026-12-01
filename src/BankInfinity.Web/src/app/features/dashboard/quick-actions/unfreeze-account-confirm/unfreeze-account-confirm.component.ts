import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AccountDto } from '../../../../core/models/account.model';
import { AccountStatus } from '../../../../core/models/enums';
import { AccountService } from '../../../../core/services/account.service';
import { ToastService } from '../../../../core/services/toast.service';
import { AccountsStore } from '../../../../core/state/accounts.store';
import { ModalComponent } from '../../../../shared/components/modal/modal.component';
import { maskAccountNumber } from '../../../../shared/utils/format-currency';

@Component({
  selector: 'app-unfreeze-account-confirm',
  standalone: true,
  imports: [ModalComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './unfreeze-account-confirm.component.html',
})
export class UnfreezeAccountConfirmComponent {
  private readonly accountService = inject(AccountService);
  private readonly accountsStore = inject(AccountsStore);
  private readonly toastService = inject(ToastService);

  readonly open = input.required<boolean>();
  readonly account = input<AccountDto | null>(null);
  readonly closed = output<void>();

  protected readonly unfreezing = signal(false);
  protected readonly maskedNumber = computed(() => {
    const account = this.account();
    return account ? maskAccountNumber(account.accountNumber) : '';
  });

  protected async confirmUnfreeze(): Promise<void> {
    const account = this.account();
    if (!account) {
      return;
    }

    this.unfreezing.set(true);
    try {
      await firstValueFrom(this.accountService.unfreeze(account.id));
      this.accountsStore.patchAccount(account.id, { status: AccountStatus.Active });
      this.toastService.success('Account unfrozen', `${maskAccountNumber(account.accountNumber)} is active again.`);
      this.closed.emit();
    } catch {
      // error.interceptor already toasted the failure — keep the dialog open so the user can retry or cancel.
    } finally {
      this.unfreezing.set(false);
    }
  }

  protected cancel(): void {
    this.closed.emit();
  }
}
