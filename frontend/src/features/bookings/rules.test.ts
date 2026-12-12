import { describe, expect, it } from 'vitest';

import { cancelConsequence, cancellation, canPay, formatCountdown, secondsLeft } from './rules';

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

describe('money of a booking', () => {
  it('offers payment only while none has arrived', () => {
    expect(canPay('Pending', undefined)).toBe(true);
    expect(canPay('Pending', 'RequiresAction')).toBe(true);
    expect(canPay('Pending', 'NeedsReview')).toBe(false);
    expect(canPay('Confirmed', undefined)).toBe(false);
  });

  it('never says nothing was charged once money is involved', () => {
    expect(cancelConsequence('Succeeded')).toBe('refund');
    expect(cancelConsequence('NeedsReview')).toBe('under-review');
    expect(cancelConsequence('RequiresAction')).toBe('nothing-charged');
    expect(cancelConsequence(undefined)).toBe('nothing-charged');
  });
});

describe('hold countdown', () => {
  it('counts down to zero and stops there', () => {
    expect(secondsLeft('2030-05-01T12:15:00+00:00', now.getTime())).toBe(900);
    expect(secondsLeft('2030-05-01T11:00:00+00:00', now.getTime())).toBe(0);
    expect(formatCountdown(905)).toBe('15:05');
  });
});
