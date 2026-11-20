import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AccountDto } from '../models/account.model';
import { AccountService } from '../services/account.service';

@Injectable({ providedIn: 'root' })
export class AccountsStore {
  private readonly accountService = inject(AccountService);

  private readonly accountsSignal = signal<AccountDto[]>([]);
  private readonly loadingSignal = signal(false);
  private readonly loadedSignal = signal(false);

  readonly accounts = this.accountsSignal.asReadonly();
  readonly loading = this.loadingSignal.asReadonly();
  readonly loaded = this.loadedSignal.asReadonly();

  async load(): Promise<void> {
    this.loadingSignal.set(true);
    try {
      const accounts = await firstValueFrom(this.accountService.listMine());
      this.accountsSignal.set(accounts);
      this.loadedSignal.set(true);
    } finally {
      this.loadingSignal.set(false);
    }
  }

  /** Prepends a newly opened account (Open Account quick action). */
  addAccount(account: AccountDto): void {
    this.accountsSignal.update((current) => [account, ...current]);
  }

  /** Optimistic partial update — call replaceAccount() once the server confirms (freeze/close/transfer). */
  patchAccount(accountId: string, patch: Partial<AccountDto>): void {
    this.accountsSignal.update((current) =>
      current.map((account) => (account.id === accountId ? { ...account, ...patch } : account)),
    );
  }

  replaceAccount(account: AccountDto): void {
    this.accountsSignal.update((current) =>
      current.map((existing) => (existing.id === account.id ? account : existing)),
    );
  }
}
