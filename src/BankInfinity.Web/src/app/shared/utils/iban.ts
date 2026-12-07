// Mirrors BankInfinity.Domain.ValueObjects.Iban for instant feedback; the server re-validates.
const COUNTRY_CODE = 'PL';
const GROUP_SIZE = 4;
// ISO 7064 letter-to-number mapping of "PL": P = 25, L = 21.
const COUNTRY_CODE_DIGITS = '2521';

const NRB_PATTERN = /^\d{26}$/;
const IBAN_PATTERN = /^PL\d{26}$/;

/** Electronic format: no whitespace, upper case; a 26-digit domestic NRB gets the PL prefix. */
export function normalizeIban(raw: string): string {
  const compact = raw.replace(/\s/g, '').toUpperCase();
  return NRB_PATTERN.test(compact) ? COUNTRY_CODE + compact : compact;
}

/** Right shape for a Polish IBAN, check digits not yet verified. */
export function isCompleteIban(raw: string): boolean {
  return IBAN_PATTERN.test(normalizeIban(raw));
}

/** Polish IBAN with valid ISO 7064 mod 97-10 check digits. */
export function isValidIban(raw: string): boolean {
  const iban = normalizeIban(raw);
  if (!IBAN_PATTERN.test(iban)) {
    return false;
  }

  // ISO 13616 reserves 00, 01 and 99; a computed pair is always within 02..98.
  const checkDigits = Number(iban.slice(2, 4));
  if (checkDigits < 2 || checkDigits > 98) {
    return false;
  }

  return mod97(iban.slice(4) + COUNTRY_CODE_DIGITS + iban.slice(2, 4)) === 1;
}

/**
 * Groups of four: "PL61 1090 1014 …". A domestic NRB (no country code) keeps the same
 * alignment, "61 1090 1014 …", so both forms line up digit for digit.
 */
export function formatIban(raw: string): string {
  const compact = raw.replace(/\s/g, '').toUpperCase();
  const leadLength = /^\d/.test(compact) ? 2 : GROUP_SIZE;
  const groups = [compact.slice(0, leadLength)];

  for (let i = leadLength; i < compact.length; i += GROUP_SIZE) {
    groups.push(compact.slice(i, i + GROUP_SIZE));
  }

  return groups.filter((group) => group !== '').join(' ');
}

/** Where the caret belongs in formatted text so that it still follows the same typed character. */
export function caretAfterFormatting(formatted: string, charactersBeforeCaret: number): number {
  if (charactersBeforeCaret <= 0) {
    return 0;
  }

  let seen = 0;
  for (let i = 0; i < formatted.length; i++) {
    if (formatted[i] !== ' ') {
      seen++;
      if (seen === charactersBeforeCaret) {
        return i + 1;
      }
    }
  }

  return formatted.length;
}

// Digit by digit: a 30-digit number does not fit in a double without losing precision.
function mod97(digits: string): number {
  let remainder = 0;
  for (const digit of digits) {
    remainder = (remainder * 10 + Number(digit)) % 97;
  }
  return remainder;
}
