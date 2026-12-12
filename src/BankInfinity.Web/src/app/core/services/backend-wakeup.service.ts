import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { BackendStatusStore } from '../state/backend-status.store';

// A backend that is starting or restarting can take 30-60s+ to answer, and the proxy in
// front of it may answer 502/503/504 in the meantime — that's not a real failure, so we
// retry through it rather than surfacing an error.
const RETRY_DELAYS_MS = [2000, 4000, 8000, 8000, 8000, 8000, 8000, 8000, 8000, 8000];

@Injectable({ providedIn: 'root' })
export class BackendWakeupService {
  private readonly http = inject(HttpClient);
  private readonly statusStore = inject(BackendStatusStore);

  async awaitBackendReady(): Promise<void> {
    this.statusStore.setStatus('checking');

    for (let attempt = 0; attempt <= RETRY_DELAYS_MS.length; attempt++) {
      if (await this.pingOnce()) {
        this.statusStore.setStatus('ready');
        return;
      }
      if (attempt === 0) {
        this.statusStore.setStatus('waking');
      }
      if (attempt < RETRY_DELAYS_MS.length) {
        await this.delay(RETRY_DELAYS_MS[attempt]);
      }
    }

    this.statusStore.setStatus('unreachable');
  }

  /** Restarts the wake-up loop — wire to a manual "Try again" button. */
  retry(): Promise<void> {
    return this.awaitBackendReady();
  }

  private async pingOnce(): Promise<boolean> {
    try {
      await firstValueFrom(this.http.get('/health/live', { responseType: 'text' }));
      return true;
    } catch {
      return false;
    }
  }

  private delay(ms: number): Promise<void> {
    return new Promise((resolve) => setTimeout(resolve, ms));
  }
}
