import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { LucideBan, LucideEye, LucideSnowflake, LucideSun } from '@lucide/angular';
import { firstValueFrom } from 'rxjs';
import { CardDto } from '../../../core/models/card.model';
import { CardStatus } from '../../../core/models/enums';
import { CardService } from '../../../core/services/card.service';
import { ToastService } from '../../../core/services/toast.service';
import { AccountsStore } from '../../../core/state/accounts.store';
import { CardsStore } from '../../../core/state/cards.store';
import { isCardExpired, maskCardNumber } from '../../../shared/utils/card';
import { CardRevealModalComponent } from '../card-reveal-modal/card-reveal-modal.component';
import { CardVisualComponent } from '../card-visual/card-visual.component';
import { TerminateCardConfirmComponent } from '../terminate-card-confirm/terminate-card-confirm.component';

@Component({
  selector: 'app-card-item',
  standalone: true,
  imports: [
    CardVisualComponent,
    CardRevealModalComponent,
    TerminateCardConfirmComponent,
    LucideEye,
    LucideSnowflake,
    LucideSun,
    LucideBan,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './card-item.component.html',
})
export class CardItemComponent {
  private readonly cardService = inject(CardService);
  private readonly cardsStore = inject(CardsStore);
  private readonly accountsStore = inject(AccountsStore);
  private readonly toastService = inject(ToastService);

  readonly card = input.required<CardDto>();

  protected readonly currency = computed(
    () => this.accountsStore.accounts().find((account) => account.id === this.card().accountId)?.currency ?? null,
  );

  protected readonly isTerminated = computed(() => this.card().status === CardStatus.Terminated);
  protected readonly canReveal = computed(
    () => !this.isTerminated() && !isCardExpired(this.card().expiryMonth, this.card().expiryYear),
  );
  protected readonly isFrozen = computed(() => this.card().status === CardStatus.Frozen);

  protected readonly toggling = signal(false);
  protected readonly revealOpen = signal(false);
  protected readonly terminateOpen = signal(false);

  protected async toggleFreeze(): Promise<void> {
    const card = this.card();
    const freezing = card.status === CardStatus.Active;

    this.toggling.set(true);
    try {
      if (freezing) {
        await firstValueFrom(this.cardService.freeze(card.id));
        this.cardsStore.patchCard(card.id, { status: CardStatus.Frozen });
        this.toastService.success('Card frozen', `${maskCardNumber(card.last4)} won't accept payments until unfrozen.`);
      } else {
        await firstValueFrom(this.cardService.unfreeze(card.id));
        this.cardsStore.patchCard(card.id, { status: CardStatus.Active });
        this.toastService.success('Card unfrozen', `${maskCardNumber(card.last4)} is active again.`);
      }
    } catch {
      // error.interceptor already toasted the failure.
    } finally {
      this.toggling.set(false);
    }
  }
}
