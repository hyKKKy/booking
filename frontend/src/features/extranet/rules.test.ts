import { describe, expect, it } from 'vitest';

import { staffActions } from './rules';

const now = new Date('2026-12-12T10:00:00Z');
const stay = { checkIn: '2026-12-12', checkOut: '2026-12-14' };

describe('staffActions', () => {
  it('leaves confirming a pending booking to an admin', () => {
    expect(staffActions({ ...stay, status: 'Pending' }, false, now)).toEqual(['cancel']);
    expect(staffActions({ ...stay, status: 'Pending' }, true, now)).toEqual(['confirm', 'cancel']);
  });

  it.each([
    ['the day before the stay', '2026-12-13', '2026-12-15', false],
    ['the first day', '2026-12-12', '2026-12-13', true],
    ['the last night', '2026-12-10', '2026-12-13', true],
    ['the departure day', '2026-12-10', '2026-12-12', false],
  ])('on %s offers check-in: %s to %s -> %s', (_, checkIn, checkOut, offered) => {
    const actions = staffActions({ checkIn, checkOut, status: 'Confirmed' }, false, now);

    expect(actions.includes('check-in')).toBe(offered);
    expect(actions).toContain('cancel');
  });

  it('only checks out a guest who is in', () => {
    expect(staffActions({ ...stay, status: 'CheckedIn' }, true, now)).toEqual(['check-out']);
  });

  it.each(['CheckedOut', 'Cancelled', 'Expired'] as const)('offers nothing for %s', (status) => {
    expect(staffActions({ ...stay, status }, true, now)).toEqual([]);
  });
});
