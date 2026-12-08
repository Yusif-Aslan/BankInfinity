import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { CardDto } from '../models/card.model';
import { CardStatus } from '../models/enums';
import { CardService } from '../services/card.service';

// Mirrors the backend limit on active and frozen cards per account.
export const MAX_CARDS_PER_ACCOUNT = 3;

/** Holds masked cards only — revealed card details are never stored here. */
@Injectable({ providedIn: 'root' })
export class CardsStore {
  private readonly cardService = inject(CardService);

  private readonly cardsSignal = signal<CardDto[]>([]);
  private readonly loadingSignal = signal(false);
  private readonly loadedSignal = signal(false);

  readonly cards = this.cardsSignal.asReadonly();
  readonly loading = this.loadingSignal.asReadonly();
  readonly loaded = this.loadedSignal.asReadonly();

  async load(): Promise<void> {
    this.loadingSignal.set(true);
    try {
      const cards = await firstValueFrom(this.cardService.listMine());
      this.cardsSignal.set(cards);
      this.loadedSignal.set(true);
    } finally {
      this.loadingSignal.set(false);
    }
  }

  /** Prepends a newly issued card. */
  addCard(card: CardDto): void {
    this.cardsSignal.update((current) => [card, ...current]);
  }

  patchCard(cardId: string, patch: Partial<CardDto>): void {
    this.cardsSignal.update((current) =>
      current.map((card) => (card.id === cardId ? { ...card, ...patch } : card)),
    );
  }

  /** Active and frozen cards on the account — the ones that count towards the limit. */
  nonTerminatedCountFor(accountId: string): number {
    return this.cardsSignal().filter(
      (card) => card.accountId === accountId && card.status !== CardStatus.Terminated,
    ).length;
  }
}
