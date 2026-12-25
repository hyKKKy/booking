import { z } from 'zod';

import { addDays, earliestToday, isDate, nightsBetween, today } from '@/lib/dates';

// The same limits as the API. The API stays the authority; this only avoids pointless requests.
export const MAX_NIGHTS = 30;
export const MAX_GUESTS = 10;

const dateString = z.string().refine(isDate);

const staySchema = z
  .object({
    checkIn: dateString,
    checkOut: dateString,
    guests: z.coerce.number().int().min(1).max(MAX_GUESTS),
  })
  .superRefine(({ checkIn, checkOut }, context) => {
    if (!isDate(checkIn) || !isDate(checkOut)) return;
    const nights = nightsBetween(checkIn, checkOut);
    if (checkIn < earliestToday() || nights < 1 || nights > MAX_NIGHTS) {
      context.addIssue({ code: 'custom', path: ['checkOut'], message: 'stay' });
    }
  });

const searchSchema = staySchema.safeExtend({ city: z.string().trim().min(2).max(100) });

export type Stay = z.infer<typeof staySchema>;
export type Search = z.infer<typeof searchSchema>;
export type SearchParams = Record<string, string | string[] | undefined>;
export type SearchErrorKey = 'city' | 'dates' | 'guests';

export function first(value: string | string[] | undefined) {
  return Array.isArray(value) ? value[0] : value;
}

function pick(params: SearchParams, keys: string[]) {
  return Object.fromEntries(keys.map((key) => [key, first(params[key])]));
}

export function parseStay(params: SearchParams): Stay | null {
  const parsed = staySchema.safeParse(pick(params, ['checkIn', 'checkOut', 'guests']));
  return parsed.success ? parsed.data : null;
}

export function parseSearch(params: SearchParams): { search: Search } | { error: SearchErrorKey } | null {
  const raw = pick(params, ['city', 'checkIn', 'checkOut', 'guests']);
  if (Object.values(raw).every((value) => value === undefined)) return null;

  const parsed = searchSchema.safeParse(raw);
  if (parsed.success) return { search: parsed.data };

  const field = parsed.error.issues[0]?.path[0];
  return { error: field === 'city' ? 'city' : field === 'guests' ? 'guests' : 'dates' };
}

export function defaultStay(): Stay {
  const checkIn = addDays(today(), 1);
  return { checkIn, checkOut: addDays(checkIn, 2), guests: 2 };
}

export function stayQuery({ checkIn, checkOut, guests }: Stay) {
  return { checkIn, checkOut, guests: String(guests) };
}
