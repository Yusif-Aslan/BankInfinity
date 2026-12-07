import { caretAfterFormatting, formatIban, isCompleteIban, isValidIban, normalizeIban } from './iban';

// Same vectors as the backend IbanTests.
const OFFICIAL_EXAMPLE = 'PL61109010140000071219812874';

describe('iban', () => {
  describe('isValidIban', () => {
    it('accepts the official example', () => {
      expect(isValidIban(OFFICIAL_EXAMPLE)).toBeTrue();
    });

    it('rejects every single-digit change of the official example', () => {
      for (let position = 2; position < OFFICIAL_EXAMPLE.length; position++) {
        for (let digit = 0; digit <= 9; digit++) {
          const replacement = String(digit);
          if (OFFICIAL_EXAMPLE[position] === replacement) {
            continue;
          }
          const tampered =
            OFFICIAL_EXAMPLE.slice(0, position) + replacement + OFFICIAL_EXAMPLE.slice(position + 1);

          expect(isValidIban(tampered)).withContext(tampered).toBeFalse();
        }
      }
    });

    it('accepts pasted forms: spaces, lower case and the domestic NRB', () => {
      expect(isValidIban('PL61 1090 1014 0000 0712 1981 2874')).toBeTrue();
      expect(isValidIban('pl61109010140000071219812874')).toBeTrue();
      expect(isValidIban(' Pl61 1090 1014 0000 0712 1981 2874 ')).toBeTrue();
      expect(isValidIban('61109010140000071219812874')).toBeTrue();
      expect(isValidIban('61 1090 1014 0000 0712 1981 2874')).toBeTrue();
    });

    it('rejects malformed input', () => {
      for (const input of [
        '',
        '   ',
        'PL6110901014000007121981287',
        'PL611090101400000712198128740',
        'DE89370400440532013000',
        'PL61-1090-1014-0000-0712-1981-2874',
        'PL6110901014000007121981287A',
        'XX61109010140000071219812874',
        'PL00109010140000071219812874',
      ]) {
        expect(isValidIban(input)).withContext(input).toBeFalse();
      }
    });
  });

  describe('normalizeIban', () => {
    it('produces the electronic format', () => {
      expect(normalizeIban(' pl61 1090 1014 0000 0712 1981 2874 ')).toBe(OFFICIAL_EXAMPLE);
      expect(normalizeIban('61 1090 1014 0000 0712 1981 2874')).toBe(OFFICIAL_EXAMPLE);
    });
  });

  describe('isCompleteIban', () => {
    it('checks shape only', () => {
      expect(isCompleteIban('PL62109010140000071219812874')).toBeTrue();
      expect(isCompleteIban('PL6210901014')).toBeFalse();
    });
  });

  describe('formatIban', () => {
    it('groups an IBAN in fours', () => {
      expect(formatIban(OFFICIAL_EXAMPLE)).toBe('PL61 1090 1014 0000 0712 1981 2874');
    });

    it('regroups partial and messy input while typing', () => {
      expect(formatIban('pl6110')).toBe('PL61 10');
      expect(formatIban('PL61 10 901')).toBe('PL61 1090 1');
      expect(formatIban('')).toBe('');
    });

    it('aligns a domestic NRB with the IBAN groups', () => {
      expect(formatIban('61109010140000071219812874')).toBe('61 1090 1014 0000 0712 1981 2874');
      expect(formatIban('611')).toBe('61 1');
    });
  });

  describe('caretAfterFormatting', () => {
    it('keeps the caret behind the same typed character', () => {
      // "PL61 1090" with the caret after "PL611" (5 characters, one space inserted before it).
      expect(caretAfterFormatting('PL61 1090', 5)).toBe(6);
      expect(caretAfterFormatting('PL61 1090', 4)).toBe(4);
      expect(caretAfterFormatting('PL61 1090', 0)).toBe(0);
      expect(caretAfterFormatting('PL61', 10)).toBe(4);
    });
  });
});
