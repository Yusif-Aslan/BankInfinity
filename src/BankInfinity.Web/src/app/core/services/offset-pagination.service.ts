import { computed, signal } from '@angular/core';
import { Observable, firstValueFrom } from 'rxjs';
import { PagedResult } from '../models/pagination.model';

export type OffsetFetchFn<T> = (page: number, pageSize: number) => Observable<PagedResult<T>>;

const DEFAULT_PAGE_SIZE = 20;

/**
 * Not a DI singleton — each consumer instantiates its own pager, mirroring CursorPager's
 * per-use design rather than sharing paged-list state app-wide.
 */
export class OffsetPager<T> {
  private readonly pageSignal = signal(1);
  private readonly resultSignal = signal<PagedResult<T> | null>(null);
  private readonly loadingSignal = signal(false);
  private readonly errorSignal = signal<unknown>(null);

  readonly page = this.pageSignal.asReadonly();
  readonly items = computed(() => this.resultSignal()?.items ?? []);
  readonly totalCount = computed(() => this.resultSignal()?.totalCount ?? 0);
  readonly totalPages = computed(() => this.resultSignal()?.totalPages ?? 0);
  readonly hasPreviousPage = computed(() => this.resultSignal()?.hasPreviousPage ?? false);
  readonly hasNextPage = computed(() => this.resultSignal()?.hasNextPage ?? false);
  readonly loading = this.loadingSignal.asReadonly();
  readonly error = this.errorSignal.asReadonly();

  constructor(
    private readonly fetchFn: OffsetFetchFn<T>,
    private readonly pageSize: number = DEFAULT_PAGE_SIZE,
  ) {}

  private requestSeq = 0;

  /**
   * `force` starts a new fetch even while one is in flight (e.g. a changed search filter);
   * whichever request was issued last wins, so a slow stale response can't overwrite it.
   */
  async goToPage(page: number, force = false): Promise<void> {
    if (page < 1 || (this.loadingSignal() && !force)) {
      return;
    }

    const seq = ++this.requestSeq;
    this.pageSignal.set(page);
    this.loadingSignal.set(true);
    this.errorSignal.set(null);

    try {
      const result = await firstValueFrom(this.fetchFn(page, this.pageSize));
      if (seq === this.requestSeq) {
        this.resultSignal.set(result);
      }
    } catch (error) {
      if (seq === this.requestSeq) {
        this.errorSignal.set(error);
      }
    } finally {
      if (seq === this.requestSeq) {
        this.loadingSignal.set(false);
      }
    }
  }

  loadFirstPage(): Promise<void> {
    return this.goToPage(1);
  }

  /** Back to page 1 with the fetch function's current filters (e.g. after the search text changed). */
  reload(): Promise<void> {
    return this.goToPage(1, true);
  }

  nextPage(): Promise<void> {
    return this.hasNextPage() ? this.goToPage(this.pageSignal() + 1) : Promise.resolve();
  }

  previousPage(): Promise<void> {
    return this.hasPreviousPage() ? this.goToPage(this.pageSignal() - 1) : Promise.resolve();
  }

  /** Re-fetches the current page — use after a mutation with no response payload to patch with. */
  refresh(): Promise<void> {
    return this.goToPage(this.pageSignal());
  }
}
