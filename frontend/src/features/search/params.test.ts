import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { defaultStay, parseSearch, parseStay } from './params';

beforeEach(() => vi.useFakeTimers({ now: new Date('2030-05-01T10:00:00Z') }));
afterEach(() => vi.useRealTimers());

const valid = { city: ' Lviv ', checkIn: '2030-05-01', checkOut: '2030-05-04', guests: '2' };

describe('parseSearch', () => {
  it('is empty when nothing was searched', () => {
    expect(parseSearch({})).toBeNull();
  });

  it('reads and trims a valid search', () => {
    expect(parseSearch(valid)).toEqual({
      search: { city: 'Lviv', checkIn: '2030-05-01', checkOut: '2030-05-04', guests: 2 },
    });
  });

  it.each([
    [{ ...valid, city: 'L' }, 'city'],
    [{ ...valid, guests: '11' }, 'guests'],
    [{ ...valid, checkIn: '2030-04-29' }, 'dates'],
    [{ ...valid, checkOut: '2030-05-01' }, 'dates'],
    [{ ...valid, checkOut: '2030-06-01' }, 'dates'],
    [{ ...valid, checkOut: 'soon' }, 'dates'],
  ])('names what is wrong with %o', (params, error) => {
    expect(parseSearch(params)).toEqual({ error });
  });

  it('accepts exactly 30 nights', () => {
    expect(parseStay({ ...valid, checkOut: '2030-05-31' })).not.toBeNull();
  });

  it('proposes a stay that passes its own rules', () => {
    const stay = defaultStay();

    expect(parseStay({ ...stay, guests: String(stay.guests) })).toEqual(stay);
  });
});
