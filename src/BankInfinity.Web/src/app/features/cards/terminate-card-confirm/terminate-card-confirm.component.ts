import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { CardDto } from '../../../core/models/card.model';
import { CardStatus } from '../../../core/models/enums';
import { CardService } from '../../../core/services/card.service';
import { ToastService } from '../../../core/services/toast.service';
import { CardsStore } from '../../../core/state/cards.store';
import { ModalComponent } from '../../../shared/components/modal/modal.component';
import { maskCardNumber } from '../../../shared/utils/card';

@Component({
  selector: 'app-terminate-card-confirm',
  standalone: true,
  imports: [ModalComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './terminate-card-confirm.component.html',
})
export class TerminateCardConfirmComponent {
  private readonly cardService = inject(CardService);
  private readonly cardsStore = inject(CardsStore);
  private readonly toastService = inject(ToastService);

  readonly open = input.required<boolean>();
  readonly card = input.required<CardDto>();
  readonly closed = output<void>();

  protected readonly terminating = signal(false);
  protected readonly maskedNumber = computed(() => maskCardNumber(this.card().last4));

  protected async confirmTerminate(): Promise<void> {
    const card = this.card();

    this.terminating.set(true);
    try {
      await firstValueFrom(this.cardService.terminate(card.id));
      this.cardsStore.patchCard(card.id, { status: CardStatus.Terminated });
      this.toastService.success('Card terminated', `${maskCardNumber(card.last4)} can no longer be used.`);
      this.closed.emit();
    } catch {
      // error.interceptor already toasted the failure — keep the dialog open so the user can retry or cancel.
    } finally {
      this.terminating.set(false);
    }
  }

  protected cancel(): void {
    this.closed.emit();
  }
}
