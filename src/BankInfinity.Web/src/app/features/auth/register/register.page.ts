import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { LucideMail, LucideUserRound } from '@lucide/angular';
import { firstValueFrom } from 'rxjs';
import { ApiError } from '../../../core/http/api-error';
import { resolveErrorMessage } from '../../../core/services/error-message.registry';
import { UserService } from '../../../core/services/user.service';
import { GlassCardComponent } from '../../../shared/components/glass-card/glass-card.component';
import { evaluatePassword, passwordStrengthValidator } from './password-strength';

interface RegisterForm {
  fullName: FormControl<string>;
  email: FormControl<string>;
  password: FormControl<string>;
  acceptTerms: FormControl<boolean>;
}

@Component({
  selector: 'app-register-page',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, GlassCardComponent, LucideUserRound, LucideMail],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './register.page.html',
})
export class RegisterPage {
  private readonly userService = inject(UserService);

  protected readonly form = new FormGroup<RegisterForm>({
    fullName: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(200)],
    }),
    email: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.email, Validators.maxLength(320)],
    }),
    password: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, passwordStrengthValidator],
    }),
    acceptTerms: new FormControl(false, {
      nonNullable: true,
      validators: [Validators.requiredTrue],
    }),
  });

  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly registeredEmail = signal<string | null>(null);

  private readonly passwordValue = toSignal(this.form.controls.password.valueChanges, { initialValue: '' });
  protected readonly passwordRequirements = computed(() => evaluatePassword(this.passwordValue() ?? ''));

  // Drives the checklist's grey->red switch and the "doesn't meet requirements" message below
  // it — without this, an invalid password blocks submit with zero visible feedback beyond an
  // easy-to-miss grey (not red) checklist item.
  protected readonly passwordTouchedOrSubmitted = signal(false);

  protected async submit(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.passwordTouchedOrSubmitted.set(true);
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    try {
      const { fullName, email, password, acceptTerms } = this.form.getRawValue();
      const result = await firstValueFrom(
        this.userService.register({ fullName, email, password, acceptTerms }),
      );
      this.registeredEmail.set(result.email);
    } catch (error) {
      this.errorMessage.set(this.describeError(error));
    } finally {
      this.submitting.set(false);
    }
  }

  private describeError(error: unknown): string {
    if (error instanceof ApiError) {
      return resolveErrorMessage(error.code, error.message, error.retryAfterSeconds).body;
    }
    return 'Something went wrong. Please try again.';
  }
}
