import { z } from 'zod';

import { isDate, nightsBetween } from '@/lib/dates';
import { isGuid } from '@/lib/guid';

// The API's limits (Common/ValidationLimits.cs). Messages are keys of extranet.errors.
const text = (min: number, max: number, message: string) => z.string().trim().min(min, message).max(max, message);
const id = z.string().refine(isGuid);
const description = z.string().trim().max(500, 'description');
const price = z
  .string()
  .trim()
  // A decimal comma is how a price is typed in Ukrainian.
  .transform((value) => value.replace(',', '.'))
  .refine((value) => /^\d+(\.\d{1,2})?$/.test(value) && Number(value) >= 0.01 && Number(value) <= 100_000, 'price')
  .transform(Number);

export const hotelSchema = z.object({
  name: text(2, 100, 'name'),
  city: text(2, 100, 'city'),
  address: text(5, 200, 'address'),
  description,
  timeZoneId: text(1, 64, 'timeZone'),
});

export const roomTypeSchema = z.object({
  name: text(2, 50, 'roomTypeName'),
  capacity: z.coerce.number('capacity').int('capacity').min(1, 'capacity').max(10, 'capacity'),
  basePrice: price,
  description: z.string().trim().max(200, 'roomTypeDescription'),
});

export const roomSchema = z.object({ number: text(1, 6, 'roomNumber'), roomTypeId: id });

/** The form asks for the first and the last night; the API wants the day after the last one. */
const nights = z
  .object({ roomTypeId: id, from: z.string().refine(isDate, 'date'), lastNight: z.string().refine(isDate, 'date') })
  .refine(({ from, lastNight }) => {
    if (!isDate(from) || !isDate(lastNight)) return true;
    const count = nightsBetween(from, lastNight) + 1;
    return count >= 1 && count <= 366;
  }, { path: ['lastNight'], message: 'range' });

export const resetPricesSchema = nights;
export const setPricesSchema = nights.safeExtend({ price });

// The API's tokens: 32 random bytes as hex.
export const invitationToken = z.string().regex(/^[0-9A-F]{64}$/);

export const inviteSchema = z.object({
  email: z.string().trim().max(254, 'email').pipe(z.email('email')),
  role: z.enum(['Owner', 'Manager']),
});

export type FieldErrorKey =
  | 'name'
  | 'city'
  | 'address'
  | 'description'
  | 'timeZone'
  | 'roomTypeName'
  | 'capacity'
  | 'price'
  | 'roomTypeDescription'
  | 'roomNumber'
  | 'date'
  | 'range'
  | 'email';
