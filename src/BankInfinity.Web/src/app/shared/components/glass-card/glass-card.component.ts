import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

const PADDING_CLASSES: Record<'sm' | 'md' | 'lg', string> = {
  sm: 'p-4',
  md: 'p-6',
  lg: 'p-8',
};

@Component({
  selector: 'app-glass-card',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<ng-content />`,
  host: {
    '[class]': 'hostClasses()',
  },
})
export class GlassCardComponent {
  readonly padding = input<'sm' | 'md' | 'lg'>('md');

  protected readonly hostClasses = computed(() => `glass-card block ${PADDING_CLASSES[this.padding()]}`);
}
