import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../environments/environment';
import { CsrfTokenResponse } from '../models/auth.model';

export const CSRF_HEADER_NAME = 'X-CSRF-TOKEN';

@Injectable({ providedIn: 'root' })
export class CsrfService {
  private readonly http = inject(HttpClient);

  private readonly tokenSignal = signal<string>('');
  private inFlight: Promise<string> | null = null;

  readonly token = this.tokenSignal.asReadonly();

  /** Drops the cached token, forcing the next ensureToken() call to fetch a fresh one. */
  invalidate(): void {
    this.tokenSignal.set('');
  }

  /** Resolves once a CSRF token is cached, fetching one if necessary. */
  async ensureToken(): Promise<string> {
    if (this.tokenSignal()) {
      return this.tokenSignal();
    }
    if (!this.inFlight) {
      this.inFlight = this.fetchToken();
    }
    return this.inFlight;
  }

  private async fetchToken(): Promise<string> {
    try {
      const response = await firstValueFrom(
        this.http.get<CsrfTokenResponse>(`${environment.apiBaseUrl}/auth/csrf-token`),
      );
      this.tokenSignal.set(response.token);
      return response.token;
    } finally {
      this.inFlight = null;
    }
  }
}
