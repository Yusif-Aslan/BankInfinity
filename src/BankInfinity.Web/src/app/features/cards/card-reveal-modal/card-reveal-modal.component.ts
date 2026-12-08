import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { NavigationStart, Router } from '@angular/router';
import { LucideCheck, LucideCopy, LucideEyeOff } from '@lucide/angular';
import { filter, firstValueFrom } from 'rxjs';
import { ApiError } from '../../../core/http/api-error';
import { CardDto, RevealedCardDto } from '../../../core/models/card.model';
import { CardService } from '../../../core/services/card.service';
import { resolveErrorMessage } from '../../../core/services/error-message.registry';
import { ModalComponent } from '../../../shared/components/modal/modal.component';
import { formatCardExpiry, formatCardNumber, maskCardNumber } from '../../../shared/utils/card';

export const REVEAL_VISIBLE_SECONDS = 30;

const COPIED_FEEDBACK_MS = 2000;

type CopyField = 'pan' | 'cvv' | 'expiry';

interface RevealForm {
  password: FormControl<string>;
}

/**
 * Step-up dialog for the full card details. They are held only in this component's signal and
 * wiped on auto-hide, on close, on navigation and on destroy — never handed to a store, storage,
 * the URL or a toast.
 */
@Component({
  selector: 'app-card-reveal-modal',
  standalone: true,
  imports: [ReactiveFormsModule, ModalComponent, LucideCopy, LucideCheck, LucideEyeOff],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './card-reveal-modal.component.html',
})
export class CardRevealModalComponent {
  private readonly cardService = inject(CardService);

  readonly open = input.required<boolean>();
  readonly card = input.required<CardDto>();
  readonly closed = output<void>();

  protected readonly visibleSeconds = REVEAL_VISIBLE_SECONDS;

  protected readonly form = new FormGroup<RevealForm>({
    password: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
  });

  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly revealed = signal<RevealedCardDto | null>(null);
  protected readonly secondsLeft = signal(REVEAL_VISIBLE_SECONDS);
  protected readonly copiedField = signal<CopyField | null>(null);

  protected readonly maskedNumber = computed(() => maskCardNumber(this.card().last4));
  protected readonly formattedPan = computed(() => {
    const details = this.revealed();
    return details ? formatCardNumber(details.pan) : '';
  });
  protected readonly formattedExpiry = computed(() => {
    const details = this.revealed();
    return details ? formatCardExpiry(details.expiryMonth, details.expiryYear) : '';
  });
  protected readonly countdownPercent = computed(() => (this.secondsLeft() / REVEAL_VISIBLE_SECONDS) * 100);

  private countdownTimer: ReturnType<typeof setInterval> | null = null;
  private copiedTimer: ReturnType<typeof setTimeout> | null = null;
  // Bumped on every clear, so a response that lands after the dialog was closed is dropped.
  private generation = 0;

  constructor() {
    effect(() => {
      this.open();
      untracked(() => this.clear());
    });

    inject(Router)
      .events.pipe(
        filter((event) => event instanceof NavigationStart),
        takeUntilDestroyed(),
      )
      .subscribe(() => this.close());

    inject(DestroyRef).onDestroy(() => this.clear());
  }

  protected async submit(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const generation = this.generation;
    const password = this.form.controls.password.value;
    this.submitting.set(true);
    this.errorMessage.set(null);

    try {
      const details = await firstValueFrom(this.cardService.reveal(this.card().id, { password }));
      if (generation !== this.generation) {
        return;
      }
      this.revealed.set(details);
      this.startCountdown();
    } catch (error) {
      if (generation === this.generation) {
        this.errorMessage.set(this.describeError(error));
      }
    } finally {
      this.submitting.set(false);
      this.form.reset();
    }
  }

  protected async copy(field: CopyField): Promise<void> {
    const details = this.revealed();
    if (!details) {
      return;
    }

    const value =
      field === 'pan' ? details.pan : field === 'cvv' ? details.cvv : this.formattedExpiry();

    try {
      await navigator.clipboard.writeText(value);
      this.copiedField.set(field);
      this.clearCopiedTimer();
      this.copiedTimer = setTimeout(() => this.copiedField.set(null), COPIED_FEEDBACK_MS);
    } catch {
      this.errorMessage.set('Your browser blocked copying. Select the text and copy it instead.');
    }
  }

  protected close(): void {
    this.clear();
    if (this.open()) {
      this.closed.emit();
    }
  }

  private startCountdown(): void {
    this.stopCountdown();
    this.secondsLeft.set(REVEAL_VISIBLE_SECONDS);
    this.countdownTimer = setInterval(() => {
      const remaining = this.secondsLeft() - 1;
      if (remaining <= 0) {
        this.close();
        return;
      }
      this.secondsLeft.set(remaining);
    }, 1000);
  }

  private clear(): void {
    this.generation++;
    this.stopCountdown();
    this.clearCopiedTimer();
    this.revealed.set(null);
    this.secondsLeft.set(REVEAL_VISIBLE_SECONDS);
    this.copiedField.set(null);
    this.errorMessage.set(null);
    this.form.reset();
  }

  private stopCountdown(): void {
    if (this.countdownTimer !== null) {
      clearInterval(this.countdownTimer);
      this.countdownTimer = null;
    }
  }

  private clearCopiedTimer(): void {
    if (this.copiedTimer !== null) {
      clearTimeout(this.copiedTimer);
      this.copiedTimer = null;
    }
  }

  private describeError(error: unknown): string {
    if (error instanceof ApiError) {
      // The login wording ("email or password") does not fit a step-up where only the password is asked.
      if (error.code === 'user.invalid_credentials') {
        return 'Incorrect password. Please try again.';
      }
      return resolveErrorMessage(error.code, error.message, error.retryAfterSeconds).body;
    }
    return 'Something went wrong. Please try again.';
  }
}
