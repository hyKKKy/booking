import type { BookingStatus } from '@/lib/api/queries';
import { today } from '@/lib/dates';

/**
 * What to offer the guest, following docs/BUSINESS_RULES.md. This only decides what is shown:
 * the API checks the same rules again when the request arrives.
 */
export function cancellation(status: BookingStatus, checkIn: string, now: Date = new Date()) {
  if (status === 'Pending') return 'allowed';
  if (status !== 'Confirmed') return 'none';
  return today(now) < checkIn ? 'allowed' : 'ask-hotel';
}

/** Whole seconds left of the hold, never negative. */
export function secondsLeft(holdExpiresAt: string, now: number) {
  return Math.max(Math.floor((Date.parse(holdExpiresAt) - now) / 1000), 0);
}

export function formatCountdown(seconds: number) {
  return `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`;
}
