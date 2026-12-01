import { Currency } from '../../core/models/enums';

const CURRENCY_ISO_CODE: Record<Currency, string> = {
  [Currency.Usd]: 'USD',
  [Currency.Eur]: 'EUR',
  [Currency.Gbp]: 'GBP',
  [Currency.Pln]: 'PLN',
};

export function currencyCode(currency: Currency): string {
  return CURRENCY_ISO_CODE[currency];
}

export function formatCurrencyAmount(amount: number, currency: Currency): string {
  return new Intl.NumberFormat('en-US', {
    style: 'currency',
    currency: CURRENCY_ISO_CODE[currency],
  }).format(amount);
}

export function maskAccountNumber(accountNumber: string): string {
  const digitsOnly = accountNumber.replace(/\D/g, '');
  const last4 = (digitsOnly || accountNumber).slice(-4);
  return `•••• •••• •••• ${last4}`;
}
