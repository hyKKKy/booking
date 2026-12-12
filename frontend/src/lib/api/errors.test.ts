import { describe, expect, it } from 'vitest';

import { createBookingErrorKey, errorKey } from './errors';

describe('API error keys', () => {
  it('tells a changed price from a sold out room', () => {
    expect(createBookingErrorKey(409, { code: 'booking.price_changed' })).toBe('priceChanged');
    expect(createBookingErrorKey(409, { detail: 'No rooms left.' })).toBe('soldOut');
  });

  it('names common statuses and never leaks the rest', () => {
    expect(errorKey(429)).toBe('rateLimited');
    expect(errorKey(404)).toBe('notFound');
    expect(errorKey(503)).toBe('unavailable');
    expect(errorKey(500)).toBe('unknown');
  });
});
