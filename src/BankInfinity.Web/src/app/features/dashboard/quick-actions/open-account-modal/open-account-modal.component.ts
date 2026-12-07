import { ChangeDetectionStrategy, Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { ApiError } from '../../../../core/http/api-error';
import { AccountStatus, AccountType, Currency } from '../../../../core/models/enums';
import { AccountService } from '../../../../core/services/account.service';
import { resolveErrorMessage } from '../../../../core/services/error-message.registry';
import { ToastService } from '../../../../core/services/toast.service';
import { AccountsStore } from '../../../../core/state/accounts.store';
import { ModalComponent } from '../../../../shared/components/modal/modal.component';
import { currencyCode } from '../../../../shared/utils/format-currency';
import { formatIban } from '../../../../shared/utils/iban';

interface OpenAccountForm {
  type: FormControl<AccountType>;
  currency: FormControl<Currency>;
}

const ACCOUNT_TYPES: readonly AccountType[] = [AccountType.Checking, AccountType.Savings];
const CURRENCIES: readonly Currency[] = [Currency.Usd, Currency.Eur, Currency.Gbp, Currency.Pln];

function combinationKey(type: AccountType, currency: Currency): string {
  return `${type}:${currency}`;
}

@Component({
  selector: 'app-open-account-modal',
  standalone: true,
  imports: [ReactiveFormsModule, ModalComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './open-account-modal.component.html',
})
export class OpenAccountModalComponent {
  private readonly accountService = inject(AccountService);
  private readonly accountsStore = inject(AccountsStore);
  private readonly toastService = inject(ToastService);

  readonly open = input.required<boolean>();
  readonly closed = output<void>();

  protected readonly AccountType = AccountType;
  protected readonly currencies = CURRENCIES;
  protected readonly currencyCode = currencyCode;

  protected readonly form = new FormGroup<OpenAccountForm>({
    type: new FormControl(AccountType.Checking, { nonNullable: true, validators: [Validators.required] }),
    currency: new FormControl(Currency.Usd, { nonNullable: true, validators: [Validators.required] }),
  });

  protected readonly submitting = signal(false);
  protected readonly bannerError = signal<string | null>(null);

  // Closed accounts don't count: the backend lets a user reopen a combination after closing it.
  private readonly heldCombinations = computed(
    () =>
      new Set(
        this.accountsStore
          .accounts()
          .filter((account) => account.status !== AccountStatus.Closed)
          .map((account) => combinationKey(account.type, account.currency)),
      ),
  );

  constructor() {
    effect(() => {
      if (this.open()) {
        untracked(() => {
          this.form.reset(this.firstFreeCombination());
          this.bannerError.set(null);
        });
      }
    });
  }

  protected isHeld(type: AccountType, currency: Currency): boolean {
    return this.heldCombinations().has(combinationKey(type, currency));
  }

  protected selectionHeld(): boolean {
    const { type, currency } = this.form.getRawValue();
    return this.isHeld(type, currency);
  }

  protected async submit(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    if (this.selectionHeld()) {
      return;
    }

    this.submitting.set(true);
    this.bannerError.set(null);

    try {
      const { type, currency } = this.form.getRawValue();
      const account = await firstValueFrom(this.accountService.open({ type, currency }));
      this.accountsStore.addAccount(account);
      this.toastService.success('Account opened', `Your new account ${formatIban(account.iban)} is ready.`);
      this.closed.emit();
    } catch (error) {
      this.bannerError.set(this.describeError(error));
    } finally {
      this.submitting.set(false);
    }
  }

  protected cancel(): void {
    this.closed.emit();
  }

  private firstFreeCombination(): { type: AccountType; currency: Currency } {
    for (const type of ACCOUNT_TYPES) {
      for (const currency of CURRENCIES) {
        if (!this.isHeld(type, currency)) {
          return { type, currency };
        }
      }
    }
    return { type: AccountType.Checking, currency: Currency.Usd };
  }

  private describeError(error: unknown): string {
    if (error instanceof ApiError) {
      return resolveErrorMessage(error.code, error.message, error.retryAfterSeconds).body;
    }
    return 'Something went wrong. Please try again.';
  }
}
