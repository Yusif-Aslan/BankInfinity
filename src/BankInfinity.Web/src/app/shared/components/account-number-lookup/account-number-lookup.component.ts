import { ChangeDetectionStrategy, Component, DestroyRef, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { LucideCircleCheck, LucideLoaderCircle } from '@lucide/angular';
import { Subject, catchError, debounceTime, distinctUntilChanged, map, of, switchMap, tap } from 'rxjs';
import { ApiError } from '../../../core/http/api-error';
import { AccountLookupDto } from '../../../core/models/account.model';
import { AccountService } from '../../../core/services/account.service';
import { currencyCode } from '../../utils/format-currency';

type LookupState = 'idle' | 'incomplete' | 'checking' | 'found' | 'notFound' | 'error';

const ACCOUNT_NUMBER_PATTERN = /^BI\d{9}$/;
const LOOKUP_DEBOUNCE_MS = 300;

/** Same normalisation as the backend: tolerate lower case, spaces and dashes when pasted. */
export function normalizeAccountNumber(raw: string): string {
  return raw.replace(/[^a-z0-9]/gi, '').toUpperCase();
}

/**
 * Account-number field with "confirmation of payee": as soon as a well-formed number is typed it
 * resolves it and shows the (masked) holder name, so nobody sends money to a typo.
 */
@Component({
  selector: 'app-account-number-lookup',
  standalone: true,
  imports: [LucideLoaderCircle, LucideCircleCheck],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <label [for]="inputId()" class="mb-1.5 block text-sm font-medium text-[var(--text-secondary)]">{{ label() }}</label>
    <div class="relative">
      <input
        [id]="inputId()"
        type="text"
        inputmode="text"
        autocomplete="off"
        spellcheck="false"
        placeholder="BI123456789"
        maxlength="20"
        [value]="text()"
        (input)="onInput($any($event.target).value)"
        (blur)="touched.set(true)"
        class="w-full rounded-[var(--radius-control)] border border-[var(--glass-border)] bg-white/5 px-3 py-2.5 pr-9 font-mono text-sm uppercase tracking-wide text-[var(--text-primary)] outline-none placeholder:normal-case placeholder:text-[var(--text-muted)] focus:border-[var(--accent-cyber-blue)]"
      />
      @if (state() === 'checking') {
        <svg lucideLoaderCircle class="absolute right-3 top-1/2 h-4 w-4 -translate-y-1/2 animate-spin text-[var(--text-muted)]"></svg>
      } @else if (state() === 'found') {
        <svg lucideCircleCheck class="absolute right-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[var(--accent-emerald)]"></svg>
      }
    </div>
    @switch (state()) {
      @case ('found') {
        <p class="mt-1.5 text-xs text-[var(--accent-emerald)]">
          {{ match()!.holderName }} · {{ currencyLabel(match()!.currency) }}
        </p>
      }
      @case ('notFound') {
        <p class="mt-1.5 text-xs text-[var(--danger)]">No active account with this number.</p>
      }
      @case ('error') {
        <p class="mt-1.5 text-xs text-[var(--danger)]">Couldn't check this account right now. Try again.</p>
      }
      @case ('incomplete') {
        @if (touched()) {
          <p class="mt-1.5 text-xs text-[var(--danger)]">Account numbers look like BI followed by 9 digits.</p>
        }
      }
    }
  `,
})
export class AccountNumberLookupComponent {
  private readonly accountService = inject(AccountService);

  readonly inputId = input('account-number');
  readonly label = input('Account number');
  /** Emits the resolved account, or null whenever the field no longer points at one. */
  readonly resolved = output<AccountLookupDto | null>();

  protected readonly text = signal('');
  protected readonly state = signal<LookupState>('idle');
  protected readonly match = signal<AccountLookupDto | null>(null);
  protected readonly touched = signal(false);

  private readonly input$ = new Subject<string>();

  constructor() {
    this.input$
      .pipe(
        map(normalizeAccountNumber),
        distinctUntilChanged(),
        tap((value) => {
          // Any edit invalidates the previous match immediately — never submit against a stale one.
          this.setMatch(null);
          this.state.set(value === '' ? 'idle' : ACCOUNT_NUMBER_PATTERN.test(value) ? 'checking' : 'incomplete');
        }),
        debounceTime(LOOKUP_DEBOUNCE_MS),
        switchMap((value) => {
          if (!ACCOUNT_NUMBER_PATTERN.test(value)) {
            return of(null);
          }
          return this.accountService.lookup(value).pipe(
            map((found): LookupState | AccountLookupDto => found),
            catchError((error: unknown) =>
              of<LookupState>(error instanceof ApiError && error.status === 404 ? 'notFound' : 'error'),
            ),
          );
        }),
        takeUntilDestroyed(inject(DestroyRef)),
      )
      .subscribe((outcome) => {
        if (outcome === null) {
          return;
        }
        if (typeof outcome === 'string') {
          this.state.set(outcome);
          return;
        }
        this.setMatch(outcome);
        this.state.set('found');
      });
  }

  protected onInput(value: string): void {
    this.text.set(value);
    this.input$.next(value);
  }

  protected readonly currencyLabel = currencyCode;

  private setMatch(value: AccountLookupDto | null): void {
    if (this.match() !== value) {
      this.match.set(value);
      this.resolved.emit(value);
    }
  }
}
