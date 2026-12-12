import { describe, expect, it } from 'vitest';

import { cancellation, formatCountdown, secondsLeft } from './rules';

const now = new Date('2030-05-01T12:00:00Z');

describe('cancellation', () => {
  it.each([
    ['Pending', '2030-05-01', 'allowed'],
    ['Confirmed', '2030-05-02', 'allowed'],
    ['Confirmed', '2030-05-01', 'ask-hotel'],
    ['CheckedIn', '2030-05-01', 'none'],
    ['CheckedOut', '2030-04-01', 'none'],
    ['Cancelled', '2030-06-01', 'none'],
    ['Expired', '2030-06-01', 'none'],
  ] as const)('%s with check-in %s is %s', (status, checkIn, expected) => {
    expect(cancellation(status, checkIn, now)).toBe(expected);
  });
});

describe('hold countdown', () => {
  it('counts down to zero and stops there', () => {
    expect(secondsLeft('2030-05-01T12:15:00+00:00', now.getTime())).toBe(900);
    expect(secondsLeft('2030-05-01T11:00:00+00:00', now.getTime())).toBe(0);
    expect(formatCountdown(905)).toBe('15:05');
  });
});
