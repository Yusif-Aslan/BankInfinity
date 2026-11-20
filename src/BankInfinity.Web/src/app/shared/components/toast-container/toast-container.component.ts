import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { LucideCircleCheck, LucideCircleX, LucideInfo, LucideTriangleAlert, LucideX } from '@lucide/angular';
import { ToastService, ToastSeverity } from '../../../core/services/toast.service';

const SEVERITY_CLASSES: Record<ToastSeverity, string> = {
  success: 'border-l-emerald-400 text-emerald-400',
  warning: 'border-l-amber-400 text-amber-400',
  danger: 'border-l-red-400 text-red-400',
  info: 'border-l-sky-400 text-sky-400',
};

@Component({
  selector: 'app-toast-container',
  standalone: true,
  imports: [LucideCircleCheck, LucideTriangleAlert, LucideCircleX, LucideInfo, LucideX],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="pointer-events-none fixed bottom-24 right-4 z-50 flex w-full max-w-sm flex-col gap-3">
      @for (toast of toastService.toasts(); track toast.id) {
        <div
          class="glass-card pointer-events-auto flex items-start gap-3 border-l-4 p-4 shadow-lg"
          [class]="severityClass(toast.severity)"
          (mouseenter)="toastService.pause(toast.id)"
          (mouseleave)="toastService.resume(toast.id)"
        >
          @switch (toast.severity) {
            @case ('success') {
              <svg lucideCircleCheck class="mt-0.5 h-5 w-5 shrink-0"></svg>
            }
            @case ('warning') {
              <svg lucideTriangleAlert class="mt-0.5 h-5 w-5 shrink-0"></svg>
            }
            @case ('danger') {
              <svg lucideCircleX class="mt-0.5 h-5 w-5 shrink-0"></svg>
            }
            @case ('info') {
              <svg lucideInfo class="mt-0.5 h-5 w-5 shrink-0"></svg>
            }
          }
          <div class="min-w-0 flex-1">
            <p class="text-sm font-semibold text-[var(--text-primary)]">{{ toast.title }}</p>
            @if (toast.message) {
              <p class="mt-1 text-sm text-[var(--text-secondary)]">{{ toast.message }}</p>
            }
          </div>
          <button
            type="button"
            class="shrink-0 text-[var(--text-muted)] transition-colors hover:text-[var(--text-primary)]"
            (click)="toastService.dismiss(toast.id)"
            aria-label="Dismiss notification"
          >
            <svg lucideX class="h-4 w-4"></svg>
          </button>
        </div>
      }
    </div>
  `,
})
export class ToastContainerComponent {
  protected readonly toastService = inject(ToastService);

  protected severityClass(severity: ToastSeverity): string {
    return SEVERITY_CLASSES[severity];
  }
}
