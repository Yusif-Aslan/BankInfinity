import { ChangeDetectionStrategy, Component, effect, inject, input, output, signal, untracked } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { ApiError } from '../../../../core/http/api-error';
import { AccountType, Currency } from '../../../../core/models/enums';
import { AccountService } from '../../../../core/services/account.service';
import { resolveErrorMessage } from '../../../../core/services/error-message.registry';
import { ToastService } from '../../../../core/services/toast.service';
import { AccountsStore } from '../../../../core/state/accounts.store';
import { ModalComponent } from '../../../../shared/components/modal/modal.component';

interface OpenAccountForm {
  type: FormControl<AccountType>;
  currency: FormControl<Currency>;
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
  protected readonly Currency = Currency;

  protected readonly form = new FormGroup<OpenAccountForm>({
    type: new FormControl(AccountType.Checking, { nonNullable: true, validators: [Validators.required] }),
    currency: new FormControl(Currency.Usd, { nonNullable: true, validators: [Validators.required] }),
  });

  protected readonly submitting = signal(false);
  protected readonly bannerError = signal<string | null>(null);

  constructor() {
    effect(() => {
      if (this.open()) {
        untracked(() => {
          this.form.reset({ type: AccountType.Checking, currency: Currency.Usd });
          this.bannerError.set(null);
        });
      }
    });
  }

  protected async submit(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.bannerError.set(null);

    try {
      const { type, currency } = this.form.getRawValue();
      const account = await firstValueFrom(this.accountService.open({ type, currency }));
      this.accountsStore.addAccount(account);
      this.toastService.success('Account opened', `Your new account ${account.accountNumber} is ready.`);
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

  private describeError(error: unknown): string {
    if (error instanceof ApiError) {
      return resolveErrorMessage(error.code, error.message).body;
    }
    return 'Something went wrong. Please try again.';
  }
}
