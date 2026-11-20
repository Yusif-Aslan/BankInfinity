import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AuthSessionResponse } from '../models/auth.model';
import { UserRole } from '../models/enums';
import { UserDto } from '../models/user.model';
import { AuthService } from '../services/auth.service';
import { UserService } from '../services/user.service';

const AUTH_CHANNEL = 'bankinfinity-auth';

type AuthBroadcast = { type: 'signed-in'; userId: string } | { type: 'signed-out' };

@Injectable({ providedIn: 'root' })
export class AuthStore {
  private readonly authService = inject(AuthService);
  private readonly userService = inject(UserService);

  private readonly sessionSignal = signal<AuthSessionResponse | null>(null);
  private readonly currentUserSignal = signal<UserDto | null>(null);
  private readonly bootstrappedSignal = signal(false);

  readonly session = this.sessionSignal.asReadonly();
  readonly currentUser = this.currentUserSignal.asReadonly();
  readonly bootstrapped = this.bootstrappedSignal.asReadonly();

  readonly isAuthenticated = computed(() => this.sessionSignal() !== null);
  readonly isAdmin = computed(() => this.sessionSignal()?.role === UserRole.Admin);

  // Auth cookies are shared by every tab, so signing in or out in one tab silently changes who
  // every other tab is acting as. Tabs tell each other, and a tab whose identity changed
  // reloads, so it never shows (say) admin screens while sending a customer's cookie.
  private readonly channel = typeof BroadcastChannel === 'undefined' ? null : new BroadcastChannel(AUTH_CHANNEL);

  constructor() {
    this.channel?.addEventListener('message', (event: MessageEvent<AuthBroadcast>) => {
      const mine = this.sessionSignal()?.userId ?? null;
      const theirs = event.data.type === 'signed-in' ? event.data.userId : null;
      if (mine !== theirs) {
        window.location.assign('/');
      }
    });
  }

  async login(email: string, password: string): Promise<void> {
    const session = await firstValueFrom(this.authService.login({ email, password }));
    await this.applySession(session);
    this.channel?.postMessage({ type: 'signed-in', userId: session.userId } satisfies AuthBroadcast);
  }

  /** Attempts to restore a session from the refresh cookie on app boot; never throws. */
  async bootstrapSession(): Promise<void> {
    try {
      const session = await firstValueFrom(this.authService.refresh());
      await this.applySession(session);
    } catch {
      this.clearSession();
    } finally {
      this.bootstrappedSignal.set(true);
    }
  }

  async logout(): Promise<void> {
    try {
      await firstValueFrom(this.authService.logout());
    } finally {
      this.clearSession();
      this.channel?.postMessage({ type: 'signed-out' } satisfies AuthBroadcast);
    }
  }

  clearSession(): void {
    this.sessionSignal.set(null);
    this.currentUserSignal.set(null);
  }

  private async applySession(session: AuthSessionResponse): Promise<void> {
    this.sessionSignal.set(session);
    const user = await firstValueFrom(this.userService.getById(session.userId));
    this.currentUserSignal.set(user);
  }
}
