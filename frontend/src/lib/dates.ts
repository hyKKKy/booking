// Stay dates are calendar dates ("2030-05-01"). They are never read in the browser's time zone.
const DAY_MS = 86_400_000;

export function toUtcDate(date: string) {
  return new Date(`${date}T00:00:00Z`);
}

export function isDate(value: string) {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value)) return false;
  const parsed = toUtcDate(value);
  // Rejects dates such as 2030-02-30, which Date would roll over into March.
  return !Number.isNaN(parsed.getTime()) && parsed.toISOString().startsWith(value);
}

export function addDays(date: string, days: number) {
  return new Date(toUtcDate(date).getTime() + days * DAY_MS).toISOString().slice(0, 10);
}

export function nightsBetween(checkIn: string, checkOut: string) {
  return Math.round((toUtcDate(checkOut).getTime() - toUtcDate(checkIn).getTime()) / DAY_MS);
}

/** "Today" as the API sees it: the UTC date. */
export function today(now: Date = new Date()) {
  return now.toISOString().slice(0, 10);
}
