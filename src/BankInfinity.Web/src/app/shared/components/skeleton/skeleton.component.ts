import { ChangeDetectionStrategy, Component } from '@angular/core';

@Component({
  selector: 'app-skeleton',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: '',
  host: {
    class: 'block animate-pulse rounded-[var(--radius-card)] bg-white/5',
    'aria-hidden': 'true',
  },
})
export class SkeletonComponent {}
