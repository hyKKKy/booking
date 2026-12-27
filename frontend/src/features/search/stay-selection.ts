import { nightsBetween } from '@/lib/dates';

import { MAX_NIGHTS } from './params';

export type StayDraft = { checkIn: string; checkOut: string };
export type StayEnd = keyof StayDraft;

const fits = (checkIn: string, checkOut: string) => {
  const nights = nightsBetween(checkIn, checkOut);
  return nights >= 1 && nights <= MAX_NIGHTS;
};

/**
 * What a picked day means while choosing one end of the stay, and which end to ask for next (null when the
 * stay is complete). A day that cannot end the current stay starts a new one.
 */
export function pickStayDate(stay: StayDraft, end: StayEnd, day: string): { stay: StayDraft; next: StayEnd | null } {
  if (end === 'checkOut' && stay.checkIn && fits(stay.checkIn, day)) {
    return { stay: { ...stay, checkOut: day }, next: null };
  }
  const checkOut = stay.checkOut && fits(day, stay.checkOut) ? stay.checkOut : '';
  return { stay: { checkIn: day, checkOut }, next: 'checkOut' };
}
