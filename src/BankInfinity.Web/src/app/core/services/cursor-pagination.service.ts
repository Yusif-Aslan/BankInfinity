import { signal } from '@angular/core';
import { Observable, firstValueFrom } from 'rxjs';
import { CursorPagedResult } from '../models/pagination.model';

export type CursorFetchFn<T> = (cursor: string | null, limit: number) => Observable<CursorPagedResult<T>>;

const DEFAULT_LIMIT = 25;

/**
 * Not a DI singleton — each consumer instantiates its own pager (e.g. one per selected
 * account), since pagination state is inherently per-use, not app-wide.
 */
export class CursorPager<T> {
  private cursor: string | null = null;

  private readonly itemsSignal = signal<T[]>([]);
  private readonly hasMoreSignal = signal(true);
  private readonly loadingSignal = signal(false);
  private readonly errorSignal = signal<unknown>(null);

  readonly items = this.itemsSignal.asReadonly();
  readonly hasMore = this.hasMoreSignal.asReadonly();
  readonly loading = this.loadingSignal.asReadonly();
  readonly error = this.errorSignal.asReadonly();

  constructor(
    private readonly fetchFn: CursorFetchFn<T>,
    private readonly limit: number = DEFAULT_LIMIT,
  ) {}

  async loadMore(): Promise<void> {
    if (this.loadingSignal() || !this.hasMoreSignal()) {
      return;
    }

    this.loadingSignal.set(true);
    this.errorSignal.set(null);

    try {
      // The cursor is an opaque, server-issued Base64Url token — never constructed or
      // decoded here, just threaded straight back into the next request.
      const result = await firstValueFrom(this.fetchFn(this.cursor, this.limit));
      this.itemsSignal.update((current) => [...current, ...result.items]);
      this.cursor = result.nextCursor;
      this.hasMoreSignal.set(result.hasMore);
    } catch (error) {
      this.errorSignal.set(error);
      throw error;
    } finally {
      this.loadingSignal.set(false);
    }
  }

  reset(): void {
    this.cursor = null;
    this.itemsSignal.set([]);
    this.hasMoreSignal.set(true);
    this.errorSignal.set(null);
  }
}
