import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-footer',
  standalone: true,
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <footer
      class="flex flex-wrap items-center justify-center gap-x-4 gap-y-1 px-6 pb-6 text-xs text-[var(--text-muted)]"
    >
      <span>BankInfinity — demo application, no real money</span>
      <a routerLink="/terms" class="hover:text-[var(--text-primary)] hover:underline">Terms of Service</a>
      <a routerLink="/privacy" class="hover:text-[var(--text-primary)] hover:underline">Privacy Policy</a>
    </footer>
  `,
})
export class AppFooterComponent {}
