import { describe, expect, it } from 'vitest';

import type { ManagedHotel } from '@/lib/api/partner-queries';

import { hotelFields } from './hotel-fields';

function timeZoneField(timeZoneId?: string) {
  const hotel = timeZoneId === undefined ? undefined : ({ timeZoneId } as ManagedHotel);
  return hotelFields((key) => key, hotel).find((field) => field.name === 'timeZoneId')!;
}

describe('hotelFields time zone', () => {
  it.each([undefined, 'UTC', 'Europe/Kyiv', 'Europe/Kiev', 'Etc/GMT+3'])('offers the selected value for %s', (saved) => {
    const field = timeZoneField(saved);

    expect(field.value).toBe(saved ?? 'Europe/Kyiv');
    expect(field.options!.map((option) => option.value)).toContain(field.value);
  });
});
