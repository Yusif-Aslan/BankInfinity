import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LucideArrowLeft } from '@lucide/angular';
import { CardDto } from '../../core/models/card.model';
import { CardStatus, Currency } from '../../core/models/enums';
import { AccountsStore } from '../../core/state/accounts.store';
import { CardsStore } from '../../core/state/cards.store';
import { GlassCardComponent } from '../../shared/components/glass-card/glass-card.component';
import { SkeletonComponent } from '../../shared/components/skeleton/skeleton.component';
import { currencyCode } from '../../shared/utils/format-currency';
import { formatIban } from '../../shared/utils/iban';
import { CardItemComponent } from './card-item/card-item.component';

interface CardGroup {
  accountId: string;
  iban: string;
  currency: Currency | null;
  cards: CardDto[];
}

@Component({
  selector: 'app-cards-page',
  standalone: true,
  imports: [RouterLink, GlassCardComponent, SkeletonComponent, CardItemComponent, LucideArrowLeft],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './cards.page.html',
})
export class CardsPage {
  private readonly accountsStore = inject(AccountsStore);
  protected readonly cardsStore = inject(CardsStore);

  protected readonly formatIban = formatIban;
  protected readonly currencyCode = currencyCode;

  // One group per account, in the order the accounts are listed; terminated cards go last.
  protected readonly groups = computed<CardGroup[]>(() => {
    const accountOrder = this.accountsStore.accounts().map((account) => account.id);
    const currencies = new Map(this.accountsStore.accounts().map((account) => [account.id, account.currency]));
    const groups = new Map<string, CardGroup>();

    for (const card of this.cardsStore.cards()) {
      const group = groups.get(card.accountId) ?? {
        accountId: card.accountId,
        iban: card.iban,
        currency: currencies.get(card.accountId) ?? null,
        cards: [],
      };
      group.cards.push(card);
      groups.set(card.accountId, group);
    }

    const rank = (accountId: string) => {
      const index = accountOrder.indexOf(accountId);
      return index === -1 ? Number.MAX_SAFE_INTEGER : index;
    };
    const terminatedLast = (a: CardDto, b: CardDto) =>
      Number(a.status === CardStatus.Terminated) - Number(b.status === CardStatus.Terminated);

    return [...groups.values()]
      .sort((a, b) => rank(a.accountId) - rank(b.accountId))
      .map((group) => ({ ...group, cards: [...group.cards].sort(terminatedLast) }));
  });

  constructor() {
    if (!this.accountsStore.loaded()) {
      void this.accountsStore.load();
    }
    void this.loadCards();
  }

  protected async loadCards(): Promise<void> {
    try {
      await this.cardsStore.load();
    } catch {
      // error.interceptor already toasted the failure; the template offers a retry.
    }
  }
}
