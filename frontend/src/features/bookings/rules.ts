import type { BookingStatus, PaymentStatus } from '@/lib/api/queries';
import { today } from '@/lib/dates';

/**
 * What to offer the guest, following docs/BUSINESS_RULES.md. This only decides what is shown:
 * the API checks the same rules again when the request arrives.
 */
export function cancellation(status: BookingStatus, checkIn: string, now: Date = new Date(), timeZone = 'UTC') {
  if (status === 'Pending') return 'allowed';
  if (status !== 'Confirmed') return 'none';
  return today(now, timeZone) < checkIn ? 'allowed' : 'ask-hotel';
}

/** Paying is offered only while nothing has reached the provider for this booking. */
export function canPay(status: BookingStatus, payment: PaymentStatus | undefined) {
  return status === 'Pending' && (payment === undefined || payment === 'RequiresAction');
}

/** What cancelling means for the guest's money. */
export function cancelConsequence(payment: PaymentStatus | undefined) {
  if (payment === 'Succeeded') return 'refund';
  if (payment === undefined || payment === 'RequiresAction') return 'nothing-charged';
  return 'under-review';
}

/** Whole seconds left of the hold, never negative. */
export function secondsLeft(holdExpiresAt: string, now: number) {
  return Math.max(Math.floor((Date.parse(holdExpiresAt) - now) / 1000), 0);
}

export function formatCountdown(seconds: number) {
  return `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`;
}
