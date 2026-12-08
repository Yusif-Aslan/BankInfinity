import { ComponentFixture, TestBed, fakeAsync, flushMicrotasks, tick } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { ApiError } from '../../../core/http/api-error';
import { CardDto, RevealedCardDto } from '../../../core/models/card.model';
import { CardStatus } from '../../../core/models/enums';
import { CardService } from '../../../core/services/card.service';
import { CardRevealModalComponent, REVEAL_VISIBLE_SECONDS } from './card-reveal-modal.component';

const CARD: CardDto = {
  id: '01930000-0000-7000-8000-000000000001',
  accountId: '01930000-0000-7000-8000-000000000002',
  iban: 'PL61109010140000071219812874',
  last4: '1234',
  expiryMonth: 12,
  expiryYear: 2099,
  status: CardStatus.Active,
  cardholderName: 'JANE DOE',
};

const DETAILS: RevealedCardDto = {
  pan: '4000123456781234',
  cvv: '987',
  expiryMonth: 12,
  expiryYear: 2099,
};

describe('CardRevealModalComponent', () => {
  let fixture: ComponentFixture<CardRevealModalComponent>;
  let cardService: jasmine.SpyObj<CardService>;
  let closedSpy: jasmine.Spy;

  beforeEach(async () => {
    cardService = jasmine.createSpyObj<CardService>('CardService', ['reveal']);
    cardService.reveal.and.returnValue(of(DETAILS));

    await TestBed.configureTestingModule({
      imports: [CardRevealModalComponent],
      providers: [
        provideRouter([{ path: 'elsewhere', children: [] }]),
        { provide: CardService, useValue: cardService },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(CardRevealModalComponent);
    fixture.componentRef.setInput('card', CARD);
    fixture.componentRef.setInput('open', true);
    closedSpy = jasmine.createSpy('closed');
    fixture.componentInstance.closed.subscribe(closedSpy);
    fixture.detectChanges();
  });

  function element(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function revealedDetails(): RevealedCardDto | null {
    return fixture.componentInstance['revealed']();
  }

  function submitPassword(password: string): void {
    const input = element().querySelector<HTMLInputElement>('#reveal-password')!;
    input.value = password;
    input.dispatchEvent(new Event('input'));
    element().querySelector('form')!.dispatchEvent(new Event('submit'));
    flushMicrotasks();
    fixture.detectChanges();
  }

  function countdownText(): string | undefined {
    return element().querySelector('[data-testid="reveal-countdown"]')?.textContent?.trim();
  }

  it('shows the details with a countdown and hides them after 30 seconds', fakeAsync(() => {
    submitPassword('correct-password');

    expect(cardService.reveal).toHaveBeenCalledOnceWith(CARD.id, { password: 'correct-password' });
    expect(element().querySelector('[data-testid="reveal-pan"]')?.textContent?.trim()).toBe('4000 1234 5678 1234');
    expect(element().querySelector('[data-testid="reveal-cvv"]')?.textContent?.trim()).toBe('987');
    expect(countdownText()).toBe(`${REVEAL_VISIBLE_SECONDS}s`);

    tick(1000);
    fixture.detectChanges();
    expect(countdownText()).toBe('29s');

    tick((REVEAL_VISIBLE_SECONDS - 2) * 1000);
    fixture.detectChanges();
    expect(countdownText()).toBe('1s');
    expect(revealedDetails()).toEqual(DETAILS);

    tick(1000);
    fixture.detectChanges();
    expect(revealedDetails()).toBeNull();
    expect(element().querySelector('[data-testid="reveal-pan"]')).toBeNull();
    expect(closedSpy).toHaveBeenCalledTimes(1);
  }));

  it('clears the details and stops the countdown when destroyed', fakeAsync(() => {
    submitPassword('correct-password');
    expect(revealedDetails()).toEqual(DETAILS);

    const component = fixture.componentInstance;
    fixture.destroy();

    // fakeAsync would also fail on a countdown interval left running after destroy.
    expect(component['revealed']()).toBeNull();
  }));

  it('clears the details immediately when the dialog is closed', fakeAsync(() => {
    submitPassword('correct-password');

    const hideButton = Array.from(element().querySelectorAll('button')).find((button) =>
      button.textContent?.includes('Hide now'),
    )!;
    hideButton.click();

    expect(revealedDetails()).toBeNull();
    expect(closedSpy).toHaveBeenCalledTimes(1);
  }));

  it('clears the details when the route changes', fakeAsync(() => {
    submitPassword('correct-password');

    void TestBed.inject(Router).navigateByUrl('/elsewhere');
    tick();

    expect(revealedDetails()).toBeNull();
    expect(closedSpy).toHaveBeenCalledTimes(1);
  }));

  it('shows the rate-limit message with the retry time on 429', fakeAsync(() => {
    cardService.reveal.and.returnValue(
      throwError(
        () => new ApiError({ status: 429, title: 'common.rate_limited', detail: 'Too many requests.' }, false, 42),
      ),
    );

    submitPassword('any-password');

    const error = element().querySelector('[data-testid="reveal-error"]')?.textContent ?? '';
    expect(error).toContain("You've made too many requests in a short time.");
    expect(error).toContain('Try again in 42 seconds.');
    expect(revealedDetails()).toBeNull();
  }));

  it('does not write the details to the console or web storage', fakeAsync(() => {
    const consoleSpies = (['log', 'info', 'debug', 'warn', 'error'] as const).map((method) => spyOn(console, method));

    submitPassword('correct-password');
    tick(REVEAL_VISIBLE_SECONDS * 1000);

    for (const spy of consoleSpies) {
      expect(spy).not.toHaveBeenCalled();
    }
    for (const storage of [localStorage, sessionStorage]) {
      for (let index = 0; index < storage.length; index++) {
        expect(storage.getItem(storage.key(index)!) ?? '').not.toContain(DETAILS.pan);
      }
    }
  }));
});
