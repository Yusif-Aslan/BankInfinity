import { Injectable, inject } from '@angular/core';
import { BackendWakeupService } from './backend-wakeup.service';
import { CsrfService } from './csrf.service';
import { AuthStore } from '../state/auth.store';
import { BackendStatusStore } from '../state/backend-status.store';

@Injectable({ providedIn: 'root' })
export class AppBootstrapService {
  private readonly wakeupService = inject(BackendWakeupService);
  private readonly statusStore = inject(BackendStatusStore);
  private readonly csrfService = inject(CsrfService);
  private readonly authStore = inject(AuthStore);

  // Kicked off the moment this singleton is constructed (see app.config.ts's app initializer,
  // which injects this service eagerly but does NOT await it — awaiting here would block
  // Angular from rendering anything until the retry loop settles, defeating the point of the
  // root shell's wake-up UI).
  private readonly initialRun = this.execute();
  private retryInFlight: Promise<void> | null = null;

  /** Resolves once the first bootstrap attempt has settled (ready or unreachable). Guards await this. */
  whenInitiallySettled(): Promise<void> {
    return this.initialRun;
  }

  /** Re-runs wake check -> CSRF token -> silent refresh — wire to a manual "Try again" control. */
  retry(): Promise<void> {
    if (!this.retryInFlight) {
      this.retryInFlight = this.execute().finally(() => {
        this.retryInFlight = null;
      });
    }
    return this.retryInFlight;
  }

  private async execute(): Promise<void> {
    await this.wakeupService.awaitBackendReady();
    if (this.statusStore.status() !== 'ready') {
      return;
    }
    await this.csrfService.ensureToken();
    await this.authStore.bootstrapSession();
  }
}
