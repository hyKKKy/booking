import { addDays, toUtcDate, today } from '@/lib/dates';

// The API sets prices at most this far ahead (PriceOverrideService.MaxDaysAhead).
export const MAX_DAYS_AHEAD = 730;

export function shiftMonth(month: string, by: number) {
  const date = toUtcDate(`${month}-01`);
  date.setUTCMonth(date.getUTCMonth() + by);
  return date.toISOString().slice(0, 7);
}

/** The months a price can be set in. */
export function monthBounds(now: Date = new Date(), timeZone = 'UTC') {
  const day = today(now, timeZone);
  return { first: day.slice(0, 7), last: addDays(day, MAX_DAYS_AHEAD).slice(0, 7) };
}

/** A month from the URL, moved inside the bounds; anything unreadable is the current month. */
export function parseMonth(value: string | undefined, now: Date = new Date(), timeZone = 'UTC') {
  const { first, last } = monthBounds(now, timeZone);
  if (!value || !/^\d{4}-(0[1-9]|1[0-2])$/.test(value) || value < first) return first;
  return value > last ? last : value;
}

export function monthGrid(month: string) {
  const from = `${month}-01`;
  const to = `${shiftMonth(month, 1)}-01`;
  const days: string[] = [];
  for (let day = from; day < to; day = addDays(day, 1)) days.push(day);

  // Weeks start on Monday.
  return { from, to, days, leading: (toUtcDate(from).getUTCDay() + 6) % 7 };
}
