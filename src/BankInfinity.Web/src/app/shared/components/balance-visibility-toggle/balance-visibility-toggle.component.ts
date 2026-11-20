import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { LucideEye, LucideEyeOff } from '@lucide/angular';
import { UiStore } from '../../../core/state/ui.store';

@Component({
  selector: 'app-balance-visibility-toggle',
  standalone: true,
  imports: [LucideEye, LucideEyeOff],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button
      type="button"
      class="inline-flex h-8 w-8 items-center justify-center rounded-full text-white/80 transition-colors hover:bg-white/10 hover:text-white"
      (click)="uiStore.toggleBalanceVisible()"
      [attr.aria-label]="uiStore.balanceVisible() ? 'Hide balance' : 'Show balance'"
    >
      @if (uiStore.balanceVisible()) {
        <svg lucideEye class="h-4 w-4"></svg>
      } @else {
        <svg lucideEyeOff class="h-4 w-4"></svg>
      }
    </button>
  `,
})
export class BalanceVisibilityToggleComponent {
  protected readonly uiStore = inject(UiStore);
}
