import { ChangeDetectionStrategy, Component, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LucideCircleCheck, LucideCircleX, LucideLoaderCircle } from '@lucide/angular';
import { firstValueFrom } from 'rxjs';
import { ApiError } from '../../../core/http/api-error';
import { resolveErrorMessage } from '../../../core/services/error-message.registry';
import { UserService } from '../../../core/services/user.service';
import { GlassCardComponent } from '../../../shared/components/glass-card/glass-card.component';

type VerifyStatus = 'verifying' | 'success' | 'error';

@Component({
  selector: 'app-verify-email-page',
  standalone: true,
  imports: [RouterLink, GlassCardComponent, LucideLoaderCircle, LucideCircleCheck, LucideCircleX],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './verify-email.page.html',
})
export class VerifyEmailPage {
  private readonly userService = inject(UserService);

  // Bound automatically from the ?token= query param via withComponentInputBinding().
  readonly token = input<string>('');

  protected readonly status = signal<VerifyStatus>('verifying');
  protected readonly errorMessage = signal<string | null>(null);

  private lastToken: string | null = null;

  constructor() {
    effect(() => {
      const token = this.token();
      if (token === this.lastToken) {
        return;
      }
      this.lastToken = token;

      if (!token) {
        this.status.set('error');
        this.errorMessage.set('This verification link is missing its token.');
        return;
      }

      this.status.set('verifying');
      this.errorMessage.set(null);
      void this.verify(token);
    });
  }

  private async verify(token: string): Promise<void> {
    try {
      await firstValueFrom(this.userService.verifyEmail({ token }));
      this.status.set('success');
    } catch (error) {
      this.status.set('error');
      this.errorMessage.set(this.describeError(error));
    }
  }

  private describeError(error: unknown): string {
    if (error instanceof ApiError) {
      return resolveErrorMessage(error.code, error.message, error.retryAfterSeconds).body;
    }
    return 'Something went wrong. Please try again.';
  }
}
