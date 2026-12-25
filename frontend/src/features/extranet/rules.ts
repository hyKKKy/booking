import type { BookingStatus } from '@/lib/api/queries';
import { today } from '@/lib/dates';

export type StaffAction = 'confirm' | 'check-in' | 'check-out' | 'cancel';

/**
 * What to offer the staff of a hotel, following docs/BUSINESS_RULES.md. It only decides what is shown:
 * the API checks the rules again when the request arrives.
 */
export function staffActions(
  { status, checkIn, checkOut }: { status: BookingStatus; checkIn: string; checkOut: string },
  isAdmin: boolean,
  now: Date = new Date(),
  timeZone = 'UTC',
): StaffAction[] {
  const day = today(now, timeZone);
  switch (status) {
    case 'Pending':
      // By hand only an admin confirms; otherwise the payment does.
      return isAdmin ? ['confirm', 'cancel'] : ['cancel'];
    case 'Confirmed':
      return checkIn <= day && day < checkOut ? ['check-in', 'cancel'] : ['cancel'];
    case 'CheckedIn':
      return ['check-out'];
    default:
      return [];
  }
}
