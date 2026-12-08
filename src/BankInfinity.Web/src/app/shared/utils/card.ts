export function maskCardNumber(last4: string): string {
  return `•••• •••• •••• ${last4}`;
}

export function formatCardNumber(pan: string): string {
  return pan.replace(/\D/g, '').replace(/(\d{4})(?=\d)/g, '$1 ');
}

export function formatCardExpiry(expiryMonth: number, expiryYear: number): string {
  return `${String(expiryMonth).padStart(2, '0')}/${String(expiryYear % 100).padStart(2, '0')}`;
}

/** A card is valid through the last day of its expiry month (UTC), as on the backend. */
export function isCardExpired(expiryMonth: number, expiryYear: number, now: Date = new Date()): boolean {
  // Date.UTC takes a zero-based month, so the 1-based expiry month lands on the first day after it.
  return now.getTime() >= Date.UTC(expiryYear, expiryMonth, 1);
}
