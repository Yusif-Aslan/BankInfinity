import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LucideArrowRight } from '@lucide/angular';
import { CardStatus } from '../../../core/models/enums';
import { CardsStore } from '../../../core/state/cards.store';
import { SkeletonComponent } from '../../../shared/components/skeleton/skeleton.component';
import { CardItemComponent } from '../../cards/card-item/card-item.component';

@Component({
  selector: 'app-cards-section',
  standalone: true,
  imports: [RouterLink, SkeletonComponent, CardItemComponent, LucideArrowRight],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './cards-section.component.html',
})
export class CardsSectionComponent {
  protected readonly cardsStore = inject(CardsStore);

  // Terminated cards stay on the cards page only.
  protected readonly cards = computed(() =>
    this.cardsStore.cards().filter((card) => card.status !== CardStatus.Terminated),
  );
}
