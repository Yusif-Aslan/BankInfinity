import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { CardDto } from '../../../core/models/card.model';
import { CARD_STATUS_DISPLAY } from '../../../core/models/enum-display';
import { CardStatus, Currency } from '../../../core/models/enums';
import { formatCardExpiry, isCardExpired, maskCardNumber } from '../../../shared/utils/card';
import { currencyCode } from '../../../shared/utils/format-currency';
import { formatIban } from '../../../shared/utils/iban';

const EXPIRED_DISPLAY = { label: 'Expired', colorClass: 'text-amber-300 bg-black/30' };

@Component({
  selector: 'app-card-visual',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './card-visual.component.html',
})
export class CardVisualComponent {
  readonly card = input.required<CardDto>();
  /** The linked account's currency; null while accounts are still loading. */
  readonly currency = input<Currency | null>(null);

  protected readonly maskedNumber = computed(() => maskCardNumber(this.card().last4));
  protected readonly expiry = computed(() => formatCardExpiry(this.card().expiryMonth, this.card().expiryYear));
  protected readonly formattedIban = computed(() => formatIban(this.card().iban));
  protected readonly currencyLabel = computed(() => {
    const currency = this.currency();
    return currency === null ? '' : currencyCode(currency);
  });

  private readonly expired = computed(() => isCardExpired(this.card().expiryMonth, this.card().expiryYear));

  // Terminated wins over expired: a terminated card stays terminated whatever its date.
  protected readonly statusDisplay = computed(() => {
    const card = this.card();
    if (card.status !== CardStatus.Terminated && this.expired()) {
      return EXPIRED_DISPLAY;
    }
    return CARD_STATUS_DISPLAY[card.status];
  });

  protected readonly dimmed = computed(() => this.card().status !== CardStatus.Active || this.expired());
}
