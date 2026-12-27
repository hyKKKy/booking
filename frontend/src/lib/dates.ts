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

/** The date at a hotel, which is what the API calls "today" for it. An unknown zone counts as UTC. */
export function today(now: Date = new Date(), timeZone = 'UTC') {
  try {
    // The Canadian English format is year-month-day.
    return new Intl.DateTimeFormat('en-CA', { timeZone, year: 'numeric', month: '2-digit', day: '2-digit' }).format(now);
  } catch {
    return now.toISOString().slice(0, 10);
  }
}

/** The earliest "today" anywhere (UTC-12): as strict as a search can be before a hotel is known. */
export function earliestToday(now: Date = new Date()) {
  return new Date(now.getTime() - DAY_MS / 2).toISOString().slice(0, 10);
}

// The calendar widget works with Date objects at local midnight. These two only carry the year, month and day
// across, so the visitor's time zone never moves a date.
export function toCalendarDate(date: string) {
  const [year, month, day] = date.split('-').map(Number);
  return new Date(year, month - 1, day);
}

export function fromCalendarDate(date: Date) {
  const two = (value: number) => String(value).padStart(2, '0');
  return `${date.getFullYear()}-${two(date.getMonth() + 1)}-${two(date.getDate())}`;
}
