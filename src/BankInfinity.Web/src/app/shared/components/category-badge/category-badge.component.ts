import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { ExpenseCategory } from '../../../core/models/enums';
import { EXPENSE_CATEGORY_DISPLAY } from '../../../core/models/enum-display';

@Component({
  selector: 'app-category-badge',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="inline-flex items-center rounded-full px-2.5 py-1 text-xs font-medium" [class]="colorClass()">
      {{ label() }}
    </span>
  `,
})
export class CategoryBadgeComponent {
  readonly category = input.required<ExpenseCategory>();

  protected readonly label = computed(() => EXPENSE_CATEGORY_DISPLAY[this.category()].label);
  protected readonly colorClass = computed(() => EXPENSE_CATEGORY_DISPLAY[this.category()].colorClass);
}
