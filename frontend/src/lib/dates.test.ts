import { describe, expect, it } from 'vitest';

import { addDays, isDate, nightsBetween, today } from './dates';

describe('stay dates', () => {
  it('counts nights across a month and a daylight saving change', () => {
    expect(nightsBetween('2030-03-30', '2030-04-02')).toBe(3);
  });

  it('adds days across a year', () => {
    expect(addDays('2030-12-31', 1)).toBe('2031-01-01');
  });

  it('rejects dates that do not exist', () => {
    expect(isDate('2030-02-30')).toBe(false);
    expect(isDate('2030-2-3')).toBe(false);
    expect(isDate('2032-02-29')).toBe(true);
  });

  it('takes today from UTC, as the API does', () => {
    expect(today(new Date('2030-05-01T23:30:00-03:00'))).toBe('2030-05-02');
  });
});
