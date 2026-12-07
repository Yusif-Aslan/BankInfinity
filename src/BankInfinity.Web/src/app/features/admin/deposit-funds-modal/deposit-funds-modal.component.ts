import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { ApiError } from '../../../core/http/api-error';
import { AccountLookupDto } from '../../../core/models/account.model';
import { AccountService } from '../../../core/services/account.service';
import { resolveErrorMessage } from '../../../core/services/error-message.registry';
import { IdempotencyKeyService } from '../../../core/services/idempotency-key.service';
import { ToastService } from '../../../core/services/toast.service';
import { AccountNumberLookupComponent } from '../../../shared/components/account-number-lookup/account-number-lookup.component';
import { ModalComponent } from '../../../shared/components/modal/modal.component';
import { currencyCode, formatCurrencyAmount } from '../../../shared/utils/format-currency';
import { formatIban } from '../../../shared/utils/iban';

interface DepositForm {
  amount: FormControl<number | null>;
  description: FormControl<string>;
}

const MAX_DEPOSIT = 1_000_000; // mirrors DepositFundsCommandValidator.MaxSingleDeposit

@Component({
  selector: 'app-deposit-funds-modal',
  standalone: true,
  imports: [ReactiveFormsModule, ModalComponent, AccountNumberLookupComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './deposit-funds-modal.component.html',
})
export class DepositFundsModalComponent {
  private readonly accountService = inject(AccountService);
  private readonly idempotencyKeyService = inject(IdempotencyKeyService);
  private readonly toastService = inject(ToastService);

  readonly open = input.required<boolean>();
  readonly closed = output<void>();

  protected readonly maxDeposit = MAX_DEPOSIT;
  protected readonly currencyCode = currencyCode;
  protected readonly target = signal<AccountLookupDto | null>(null);
  protected readonly targetTouched = signal(false);
  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly form = new FormGroup<DepositForm>({
    amount: new FormControl<number | null>(null, {
      validators: [Validators.required, Validators.min(0.01), Validators.max(MAX_DEPOSIT)],
    }),
    description: new FormControl('Cash deposit', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(280)],
    }),
  });

  // One key per opened dialog: a double-click or retry of the same deposit can't credit twice.
  private idempotencyKey = this.idempotencyKeyService.generate();

  protected onTargetResolved(target: AccountLookupDto | null): void {
    this.target.set(target);
    this.targetTouched.set(true);
    this.idempotencyKey = this.idempotencyKeyService.generate();
  }

  protected async submit(): Promise<void> {
    const target = this.target();
    if (this.form.invalid || !target) {
      this.form.markAllAsTouched();
      this.targetTouched.set(true);
      return;
    }

    const { amount, description } = this.form.getRawValue();

    this.submitting.set(true);
    this.errorMessage.set(null);

    try {
      const transaction = await firstValueFrom(
        this.accountService.deposit(target.accountId, { amount: amount!, description }, this.idempotencyKey),
      );
      this.toastService.success(
        'Deposit complete',
        `${formatCurrencyAmount(transaction.amount, transaction.currency)} credited to ${target.holderName} (${formatIban(target.iban)}).`,
      );
      this.close();
    } catch (error) {
      this.errorMessage.set(
        error instanceof ApiError
          ? resolveErrorMessage(error.code, error.message, error.retryAfterSeconds).body
          : 'Something went wrong. Please try again.',
      );
    } finally {
      this.submitting.set(false);
    }
  }

  protected close(): void {
    this.form.reset({ amount: null, description: 'Cash deposit' });
    this.target.set(null);
    this.targetTouched.set(false);
    this.errorMessage.set(null);
    this.idempotencyKey = this.idempotencyKeyService.generate();
    this.closed.emit();
  }
}
