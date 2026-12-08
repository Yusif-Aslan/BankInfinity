import { CardStatus } from './enums';

// Masked view: never carries the full number or the security code.
export interface CardDto {
  id: string;
  accountId: string;
  iban: string;
  last4: string;
  expiryMonth: number;
  expiryYear: number;
  status: CardStatus;
  cardholderName: string;
}

// Returned once per successful password step-up; must only ever live in component-local state.
export interface RevealedCardDto {
  pan: string;
  cvv: string;
  expiryMonth: number;
  expiryYear: number;
}

export interface RevealCardRequest {
  password: string;
}
