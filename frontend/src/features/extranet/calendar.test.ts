import { describe, expect, it } from 'vitest';

import { monthBounds, monthGrid, parseMonth, shiftMonth } from './calendar';

const now = new Date('2026-12-12T10:00:00Z');

describe('shiftMonth', () => {
  it('crosses a year boundary', () => {
    expect(shiftMonth('2026-12', 1)).toBe('2027-01');
    expect(shiftMonth('2027-01', -1)).toBe('2026-12');
  });
});

describe('parseMonth', () => {
  it('keeps a month inside the bounds', () => {
    expect(parseMonth('2027-03', now)).toBe('2027-03');
  });

  it('uses the current month for nothing or nonsense', () => {
    expect(parseMonth(undefined, now)).toBe('2026-12');
    expect(parseMonth('2027-13', now)).toBe('2026-12');
    expect(parseMonth('soon', now)).toBe('2026-12');
  });

  it('moves the past and the far future to the nearest month that can be priced', () => {
    expect(parseMonth('2020-01', now)).toBe('2026-12');
    expect(parseMonth('2040-01', now)).toBe(monthBounds(now).last);
    expect(monthBounds(now).last).toBe('2028-12');
  });
});

describe('monthGrid', () => {
  it('lists every night and ends the range on the first day of the next month', () => {
    const grid = monthGrid('2028-02');

    expect(grid.days).toHaveLength(29);
    expect(grid).toMatchObject({ from: '2028-02-01', to: '2028-03-01' });
  });

  it('starts the week on Monday', () => {
    // 1 February 2027 is a Monday, 1 November 2026 a Sunday.
    expect(monthGrid('2027-02').leading).toBe(0);
    expect(monthGrid('2026-11').leading).toBe(6);
  });
});
