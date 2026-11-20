import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { LucideBanknote, LucideChevronLeft, LucideChevronRight, LucideSearch } from '@lucide/angular';
import { DepositFundsModalComponent } from './deposit-funds-modal/deposit-funds-modal.component';
import { Subject, debounceTime, distinctUntilChanged, map } from 'rxjs';
import { UserDto } from '../../core/models/user.model';
import { OffsetPager } from '../../core/services/offset-pagination.service';
import { UserService } from '../../core/services/user.service';
import { GlassCardComponent } from '../../shared/components/glass-card/glass-card.component';
import { SkeletonComponent } from '../../shared/components/skeleton/skeleton.component';
import { KycApprovalRowComponent } from './kyc-approval-row/kyc-approval-row.component';

const SEARCH_DEBOUNCE_MS = 300;
const MAX_SEARCH_LENGTH = 100; // mirrors GetUsersQueryValidator.MaxSearchLength

@Component({
  selector: 'app-user-list-page',
  standalone: true,
  imports: [
    GlassCardComponent,
    SkeletonComponent,
    KycApprovalRowComponent,
    LucideChevronLeft,
    LucideChevronRight,
    LucideSearch,
    LucideBanknote,
    DepositFundsModalComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './user-list.page.html',
})
export class UserListPage {
  private readonly userService = inject(UserService);

  protected readonly maxSearchLength = MAX_SEARCH_LENGTH;
  protected readonly depositOpen = signal(false);
  protected readonly searchText = signal('');
  // The term the current results were fetched with — drives the "no matches" message.
  protected readonly activeSearch = signal('');
  private readonly searchInput = new Subject<string>();

  // Server-side search + paging: only one page of users ever reaches the browser, however many exist.
  protected readonly pager = new OffsetPager<UserDto>((page, pageSize) =>
    this.userService.list(page, pageSize, this.activeSearch() || undefined),
  );

  constructor() {
    this.searchInput
      .pipe(
        map((value) => value.trim()),
        debounceTime(SEARCH_DEBOUNCE_MS),
        distinctUntilChanged(),
        takeUntilDestroyed(inject(DestroyRef)),
      )
      .subscribe((term) => {
        this.activeSearch.set(term);
        void this.pager.reload();
      });

    void this.pager.loadFirstPage();
  }

  protected onSearchInput(value: string): void {
    this.searchText.set(value);
    this.searchInput.next(value);
  }

  protected clearSearch(): void {
    this.onSearchInput('');
  }

  protected onApproved(): void {
    // approve-kyc returns 204 with no body, so there's nothing to patch locally — refetching
    // the current page is the simplest way to reflect the authoritative new status.
    void this.pager.refresh();
  }

  protected previousPage(): void {
    void this.pager.previousPage();
  }

  protected nextPage(): void {
    void this.pager.nextPage();
  }

  protected retry(): void {
    void this.pager.refresh();
  }
}
