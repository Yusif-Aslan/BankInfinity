import { Injectable, signal } from '@angular/core';

export type BackendStatus = 'checking' | 'ready' | 'waking' | 'unreachable';

@Injectable({ providedIn: 'root' })
export class BackendStatusStore {
  private readonly statusSignal = signal<BackendStatus>('checking');

  readonly status = this.statusSignal.asReadonly();

  setStatus(status: BackendStatus): void {
    this.statusSignal.set(status);
  }
}
