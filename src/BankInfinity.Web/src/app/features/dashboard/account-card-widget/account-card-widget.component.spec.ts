import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { AccountDto } from '../../../core/models/account.model';
import { CardDto } from '../../../core/models/card.model';
import { AccountStatus, AccountType, CardStatus, Currency } from '../../../core/models/enums';
import { CardsStore } from '../../../core/state/cards.store';
import { AccountCardWidgetComponent } from './account-card-widget.component';

const ACCOUNT: AccountDto = {
  id: '01930000-0000-7000-8000-0000000000a1',
  iban: 'PL61109010140000071219812874',
  type: AccountType.Checking,
  balance: 100,
  currency: Currency.Pln,
  status: AccountStatus.Active,
  overdraftLimit: 0,
  createdAtUtc: '2026-01-01T00:00:00Z',
};

function card(index: number, status = CardStatus.Active, accountId = ACCOUNT.id): CardDto {
  return {
    id: `01930000-0000-7000-8000-00000000000${index}`,
    accountId,
    iban: ACCOUNT.iban,
    last4: `000${index}`,
    expiryMonth: 12,
    expiryYear: 2099,
    status,
    cardholderName: 'JANE DOE',
  };
}

describe('AccountCardWidgetComponent', () => {
  let fixture: ComponentFixture<AccountCardWidgetComponent>;
  let cardsStore: CardsStore;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AccountCardWidgetComponent],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();

    cardsStore = TestBed.inject(CardsStore);
    fixture = TestBed.createComponent(AccountCardWidgetComponent);
  });

  function render(account: AccountDto, cards: CardDto[]): HTMLElement {
    for (const existing of cards) {
      cardsStore.addCard(existing);
    }
    fixture.componentRef.setInput('account', account);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  function issueButton(root: HTMLElement): HTMLButtonElement {
    return root.querySelector<HTMLButtonElement>('[data-testid="issue-card-button"]')!;
  }

  function reason(root: HTMLElement): string | undefined {
    return root.querySelector('[data-testid="issue-card-reason"]')?.textContent?.trim();
  }

  it('disables Issue card with a reason when the account already has 3 cards', () => {
    const root = render(ACCOUNT, [card(1), card(2, CardStatus.Frozen), card(3)]);

    expect(issueButton(root).disabled).toBeTrue();
    expect(reason(root)).toBe('Card limit reached (3/3)');
    expect(issueButton(root).getAttribute('aria-describedby')).toBe(`issue-card-reason-${ACCOUNT.id}`);
  });

  it('enables Issue card when terminated cards and other accounts keep the count below 3', () => {
    const root = render(ACCOUNT, [
      card(1),
      card(2),
      card(3, CardStatus.Terminated),
      card(4, CardStatus.Active, '01930000-0000-7000-8000-0000000000b2'),
    ]);

    expect(issueButton(root).disabled).toBeFalse();
    expect(reason(root)).toBeUndefined();
  });

  it('disables Issue card with a reason when the account is not active', () => {
    const root = render({ ...ACCOUNT, status: AccountStatus.Frozen }, []);

    expect(issueButton(root).disabled).toBeTrue();
    expect(reason(root)).toBe('Account is frozen');
  });
});
