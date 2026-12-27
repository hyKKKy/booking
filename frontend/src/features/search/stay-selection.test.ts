import { describe, expect, it } from 'vitest';

import { fromCalendarDate, toCalendarDate } from '@/lib/dates';

import { pickStayDate } from './stay-selection';

const stay = { checkIn: '2030-05-10', checkOut: '2030-05-12' };
const empty = { checkIn: '', checkOut: '' };

describe('pickStayDate', () => {
  it('asks for the check-out after the check-in', () => {
    expect(pickStayDate(empty, 'checkIn', '2030-05-10')).toEqual({ stay: { checkIn: '2030-05-10', checkOut: '' }, next: 'checkOut' });
  });

  it('completes the stay with a later check-out', () => {
    expect(pickStayDate(stay, 'checkOut', '2030-05-15')).toEqual({ stay: { checkIn: '2030-05-10', checkOut: '2030-05-15' }, next: null });
  });

  it('keeps a check-out that still fits a new check-in', () => {
    expect(pickStayDate(stay, 'checkIn', '2030-05-11').stay).toEqual({ checkIn: '2030-05-11', checkOut: '2030-05-12' });
  });

  it.each(['2030-05-10', '2030-05-01', '2030-06-10'])('starts over when %s cannot end the stay', (day) => {
    expect(pickStayDate(stay, 'checkOut', day)).toMatchObject({ stay: { checkIn: day }, next: 'checkOut' });
  });

  it('allows thirty nights and no more', () => {
    expect(pickStayDate(stay, 'checkOut', '2030-06-09').next).toBeNull();
    expect(pickStayDate(stay, 'checkOut', '2030-06-10').stay.checkOut).toBe('');
  });
});

describe('calendar dates', () => {
  it.each(['2030-01-01', '2030-03-31', '2030-12-31'])('carries %s through unchanged', (date) => {
    expect(fromCalendarDate(toCalendarDate(date))).toBe(date);
  });
});
