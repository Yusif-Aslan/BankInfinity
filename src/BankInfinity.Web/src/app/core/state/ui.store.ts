import { Injectable, signal } from '@angular/core';

const BALANCE_VISIBLE_STORAGE_KEY = 'bankinfinity.balanceVisible';

@Injectable({ providedIn: 'root' })
export class UiStore {
  private readonly balanceVisibleSignal = signal<boolean>(readStoredBalanceVisible());
  private readonly chatDrawerOpenSignal = signal(false);

  // Global, not per-card — every balance-visibility toggle in the UI reads/writes this same signal.
  readonly balanceVisible = this.balanceVisibleSignal.asReadonly();
  readonly chatDrawerOpen = this.chatDrawerOpenSignal.asReadonly();

  toggleBalanceVisible(): void {
    const next = !this.balanceVisibleSignal();
    this.balanceVisibleSignal.set(next);
    localStorage.setItem(BALANCE_VISIBLE_STORAGE_KEY, String(next));
  }

  toggleChatDrawer(): void {
    this.chatDrawerOpenSignal.update((open) => !open);
  }

  closeChatDrawer(): void {
    this.chatDrawerOpenSignal.set(false);
  }
}

function readStoredBalanceVisible(): boolean {
  const stored = localStorage.getItem(BALANCE_VISIBLE_STORAGE_KEY);
  return stored === null ? true : stored === 'true';
}
