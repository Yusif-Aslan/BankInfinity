import { ChangeDetectionStrategy, Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import {
  AbstractControl,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { toSignal } from '@angular/core/rxjs-interop';
import { firstValueFrom } from 'rxjs';
import { ApiError } from '../../../../core/http/api-error';
import { AccountLookupDto } from '../../../../core/models/account.model';
import { AccountNumberLookupComponent } from '../../../../shared/components/account-number-lookup/account-number-lookup.component';
import { AccountStatus } from '../../../../core/models/enums';
import { TransferFundsRequest, TransferResultDto } from '../../../../core/models/transfer.model';
import { resolveErrorMessage } from '../../../../core/services/error-message.registry';
import { IdempotencyKeyService } from '../../../../core/services/idempotency-key.service';
import { ToastService } from '../../../../core/services/toast.service';
import { TransferService } from '../../../../core/services/transfer.service';
import { AccountsStore } from '../../../../core/state/accounts.store';
import { ModalComponent } from '../../../../shared/components/modal/modal.component';
import { formatCurrencyAmount } from '../../../../shared/utils/format-currency';
import { formatIban } from '../../../../shared/utils/iban';

interface TransferForm {
  senderAccountId: FormControl<string>;
  receiverAccountId: FormControl<string>;
  amount: FormControl<number | null>;
  description: FormControl<string>;
}

// These are the only codes the modal shows next to the amount field instead of the generic banner.
const INLINE_AMOUNT_ERROR_CODES = new Set([
  'transfer.insufficient_funds',
  'transfer.non_positive_amount',
  'account.currency_mismatch',
]);

function maxTwoDecimalPlacesValidator(control: AbstractControl): ValidationErrors | null {
  const value = control.value;
  if (value === null || value === undefined || value === '') {
    return null;
  }
  const decimals = String(value).split('.')[1];
  return decimals && decimals.length > 2 ? { maxDecimals: true } : null;
}

function differentAccountsValidator(group: AbstractControl): ValidationErrors | null {
  const sender = group.get('senderAccountId')?.value;
  const receiver = group.get('receiverAccountId')?.value;
  return sender && receiver && sender === receiver ? { sameAccount: true } : null;
}

@Component({
  selector: 'app-transfer-funds-modal',
  standalone: true,
  imports: [ReactiveFormsModule, ModalComponent, AccountNumberLookupComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './transfer-funds-modal.component.html',
})
export class TransferFundsModalComponent {
  private readonly accountsStore = inject(AccountsStore);
  private readonly transferService = inject(TransferService);
  private readonly idempotencyKeyService = inject(IdempotencyKeyService);
  private readonly toastService = inject(ToastService);

  readonly open = input.required<boolean>();
  readonly closed = output<void>();

  protected readonly senderOptions = computed(() =>
    this.accountsStore.accounts().filter((account) => account.status === AccountStatus.Active),
  );

  protected readonly form = new FormGroup<TransferForm>(
    {
      senderAccountId: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
      receiverAccountId: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
      amount: new FormControl<number | null>(null, {
        validators: [Validators.required, Validators.min(0.01), Validators.max(1_000_000), maxTwoDecimalPlacesValidator],
      }),
      description: new FormControl('', {
        nonNullable: true,
        validators: [Validators.required, Validators.maxLength(280)],
      }),
    },
    { validators: differentAccountsValidator },
  );

  protected readonly submitting = signal(false);
  protected readonly bannerError = signal<string | null>(null);
  protected readonly amountFieldError = signal<string | null>(null);

  // Payee confirmed by account-number lookup; receiverAccountId is only ever set from this.
  protected readonly receiver = signal<AccountLookupDto | null>(null);
  private readonly senderId = toSignal(this.form.controls.senderAccountId.valueChanges, { initialValue: '' });
  protected readonly currencyMismatch = computed(() => {
    const receiver = this.receiver();
    const sender = this.senderOptions().find((account) => account.id === this.senderId());
    return !!receiver && !!sender && receiver.currency !== sender.currency;
  });

  protected onReceiverResolved(receiver: AccountLookupDto | null): void {
    this.receiver.set(receiver);
    this.form.controls.receiverAccountId.setValue(receiver?.accountId ?? '');
    this.form.controls.receiverAccountId.markAsTouched();
  }

  constructor() {
    // Re-seed the form with a sensible default sender every time the modal opens, without
    // making this effect re-fire whenever the accounts list happens to change for unrelated
    // reasons while the modal is already open (hence untracked around the read of senderOptions).
    effect(() => {
      if (this.open()) {
        untracked(() => this.resetForNewOpen());
      }
    });
  }

  protected formatOption(accountId: string): string {
    const account = this.senderOptions().find((candidate) => candidate.id === accountId);
    return account ? `${formatIban(account.iban)} — ${formatCurrencyAmount(account.balance, account.currency)}` : '';
  }

  protected async submit(): Promise<void> {
    if (this.form.invalid || this.currencyMismatch()) {
      this.form.markAllAsTouched();
      return;
    }

    const { senderAccountId, receiverAccountId, amount, description } = this.form.getRawValue();
    const request: TransferFundsRequest = {
      senderAccountId,
      receiverAccountId,
      amount: amount!,
      description,
    };

    const originalSender = this.accountsStore.accounts().find((account) => account.id === senderAccountId);

    this.submitting.set(true);
    this.bannerError.set(null);
    this.amountFieldError.set(null);

    // Optimistic update — reconciled with the authoritative senderBalanceAfter on success,
    // rolled back to the original balance on failure.
    if (originalSender) {
      this.accountsStore.patchAccount(senderAccountId, { balance: originalSender.balance - request.amount });
    }

    const idempotencyKey = this.idempotencyKeyService.generate();

    try {
      const result = await this.attemptTransfer(request, idempotencyKey);
      this.accountsStore.patchAccount(result.senderAccountId, { balance: result.senderBalanceAfter });
      const to = this.receiver()?.holderName;
      this.toastService.success(
        'Transfer complete',
        `Sent ${formatCurrencyAmount(request.amount, result.currency)}${to ? ` to ${to}` : ''}.`,
      );
      // A transfer between your own accounts also changes the receiving card's balance.
      if (this.accountsStore.accounts().some((account) => account.id === result.receiverAccountId)) {
        void this.accountsStore.load();
      }
      this.closed.emit();
    } catch (error) {
      if (originalSender) {
        this.accountsStore.patchAccount(senderAccountId, { balance: originalSender.balance });
      }
      this.applyError(error);
    } finally {
      this.submitting.set(false);
    }
  }

  protected cancel(): void {
    this.closed.emit();
  }

  // Reuses the same idempotency key for exactly one automatic retry when the interceptor flags
  // the failure as retryable (a CSRF-token refresh or a cold-start wake) — same logical
  // submission, so the key must not change; a genuinely new attempt starts fresh from submit().
  private async attemptTransfer(
    request: TransferFundsRequest,
    idempotencyKey: string,
    retried = false,
  ): Promise<TransferResultDto> {
    try {
      return await firstValueFrom(this.transferService.transfer(request, idempotencyKey));
    } catch (error) {
      if (!retried && error instanceof ApiError && error.retryable) {
        return this.attemptTransfer(request, idempotencyKey, true);
      }
      throw error;
    }
  }

  private applyError(error: unknown): void {
    if (error instanceof ApiError) {
      const message = resolveErrorMessage(error.code, error.message, error.retryAfterSeconds).body;
      if (INLINE_AMOUNT_ERROR_CODES.has(error.code)) {
        this.amountFieldError.set(message);
      } else {
        this.bannerError.set(message);
      }
      return;
    }
    this.bannerError.set('Something went wrong. Please try again.');
  }

  private resetForNewOpen(): void {
    const defaultSender = this.senderOptions()[0]?.id ?? '';
    this.form.reset({ senderAccountId: defaultSender, receiverAccountId: '', amount: null, description: '' });
    this.receiver.set(null);
    this.bannerError.set(null);
    this.amountFieldError.set(null);
  }
}
