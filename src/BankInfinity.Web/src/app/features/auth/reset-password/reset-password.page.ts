import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { RouterLink } from '@angular/router';
import { LucideCircleCheck, LucideCircleX } from '@lucide/angular';
import { firstValueFrom } from 'rxjs';
import { ApiError } from '../../../core/http/api-error';
import { AuthService } from '../../../core/services/auth.service';
import { resolveErrorMessage } from '../../../core/services/error-message.registry';
import { AuthStore } from '../../../core/state/auth.store';
import { GlassCardComponent } from '../../../shared/components/glass-card/glass-card.component';
import { evaluatePassword, passwordStrengthValidator } from '../register/password-strength';

interface ResetPasswordForm {
  newPassword: FormControl<string>;
  confirmPassword: FormControl<string>;
}

function passwordsMatch(group: AbstractControl): ValidationErrors | null {
  const { newPassword, confirmPassword } = (group as FormGroup<ResetPasswordForm>).getRawValue();
  return newPassword === confirmPassword ? null : { passwordMismatch: true };
}

@Component({
  selector: 'app-reset-password-page',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, GlassCardComponent, LucideCircleCheck, LucideCircleX],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './reset-password.page.html',
})
export class ResetPasswordPage {
  private readonly authService = inject(AuthService);
  private readonly authStore = inject(AuthStore);

  // Bound from the ?token= query param of the emailed link via withComponentInputBinding().
  readonly token = input<string>('');

  protected readonly form = new FormGroup<ResetPasswordForm>(
    {
      newPassword: new FormControl('', {
        nonNullable: true,
        validators: [Validators.required, passwordStrengthValidator],
      }),
      confirmPassword: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    },
    { validators: passwordsMatch },
  );

  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly done = signal(false);
  protected readonly passwordTouchedOrSubmitted = signal(false);

  private readonly passwordValue = toSignal(this.form.controls.newPassword.valueChanges, { initialValue: '' });
  protected readonly passwordRequirements = computed(() => evaluatePassword(this.passwordValue() ?? ''));

  protected async submit(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.passwordTouchedOrSubmitted.set(true);
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    try {
      const { newPassword } = this.form.getRawValue();
      await firstValueFrom(this.authService.resetPassword({ token: this.token(), newPassword }));
      // The backend revoked every session for this user; forget any local one too.
      this.authStore.clearSession();
      this.done.set(true);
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
}
