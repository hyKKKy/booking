'use server';

import { refresh } from 'next/cache';
import { getLocale } from 'next-intl/server';
import { z } from 'zod';

import { redirect } from '@/i18n/navigation';
import { apiClient } from '@/lib/api/client';
import { errorKey, type ErrorKey } from '@/lib/api/errors';
import { getCurrentUser } from '@/lib/api/partner-queries';
import { redirectToLogin } from '@/lib/auth/session';
import { addDays } from '@/lib/dates';
import { isGuid } from '@/lib/guid';

import {
  hotelSchema,
  memberSchema,
  resetPricesSchema,
  roomSchema,
  roomTypeSchema,
  setPricesSchema,
  type FieldErrorKey,
} from './schemas';

export type FormState = {
  error?: ErrorKey;
  fieldErrors?: Partial<Record<string, FieldErrorKey>>;
  // Returned so that a refused submission does not clear the form.
  values?: Record<string, string>;
  saved?: boolean;
};

type Api = Awaited<ReturnType<typeof apiClient>>;
type Specific = Partial<Record<number, ErrorKey>>;

const id = z.string().refine(isGuid);

function read(formData: FormData) {
  return Object.fromEntries([...formData].filter((entry): entry is [string, string] => typeof entry[1] === 'string'));
}

async function failure(status: number, specific: Specific): Promise<ErrorKey> {
  if (status === 401) redirectToLogin(await getLocale(), '/extranet');
  return errorKey(status, specific);
}

function validate<T>(formData: FormData, schema: z.ZodType<T>) {
  const values = read(formData);
  const parsed = schema.safeParse(values);
  if (parsed.success) return { input: parsed.data, values };

  const fieldErrors = Object.fromEntries(parsed.error.issues.map((issue) => [issue.path[0], issue.message]));
  return { refused: { fieldErrors: fieldErrors as FormState['fieldErrors'], values } };
}

/** Validates the fields, sends them and reports the outcome to the form. */
async function submit<T>(
  formData: FormData,
  schema: z.ZodType<T>,
  send: (api: Api, input: T) => Promise<{ response: Response }>,
  specific: Specific = {},
): Promise<FormState> {
  const { input, values, refused } = validate(formData, schema);
  if (refused) return refused;

  const { response } = await send(await apiClient(), input);
  if (!response.ok) return { error: await failure(response.status, specific), values };

  refresh();
  return { saved: true };
}

export async function createHotel(_: FormState, formData: FormData): Promise<FormState> {
  const { input, values, refused } = validate(formData, hotelSchema);
  if (refused) return refused;

  const api = await apiClient();
  const { data, response } = await api.POST('/api/Hotels', { body: input });
  if (!data) return { error: await failure(response.status, { 409: 'tooManyPending' }), values };

  return redirect({ href: `/extranet/properties/${data.id}/rooms`, locale: await getLocale() });
}

export async function updateHotel(_: FormState, formData: FormData) {
  return submit(formData, hotelSchema.safeExtend({ id }), (api, { id, ...body }) =>
    api.PUT('/api/Hotels/{id}', { params: { path: { id } }, body }),
  );
}

export async function createRoomType(_: FormState, formData: FormData) {
  return submit(
    formData,
    roomTypeSchema.safeExtend({ hotelId: id }),
    (api, body) => api.POST('/api/RoomTypes', { body }),
    { 409: 'duplicateName' },
  );
}

export async function updateRoomType(_: FormState, formData: FormData) {
  return submit(
    formData,
    roomTypeSchema.safeExtend({ id }),
    (api, { id, ...body }) => api.PUT('/api/RoomTypes/{id}', { params: { path: { id } }, body }),
    { 409: 'duplicateName' },
  );
}

export async function createRoom(_: FormState, formData: FormData) {
  return submit(formData, roomSchema, (api, body) => api.POST('/api/Rooms', { body }), { 409: 'duplicateRoom' });
}

export async function updateRoom(_: FormState, formData: FormData) {
  return submit(
    formData,
    roomSchema.safeExtend({ id }),
    (api, { id, ...body }) => api.PUT('/api/Rooms/{id}', { params: { path: { id } }, body }),
    { 409: 'roomConflict' },
  );
}

export async function setPrices(_: FormState, formData: FormData) {
  return submit(
    formData,
    setPricesSchema,
    (api, { roomTypeId, from, lastNight, price }) =>
      api.PUT('/api/roomtypes/{roomTypeId}/prices', {
        params: { path: { roomTypeId } },
        body: { from, to: addDays(lastNight, 1), price },
      }),
    { 400: 'invalidRange' },
  );
}

export async function resetPrices(_: FormState, formData: FormData) {
  return submit(
    formData,
    resetPricesSchema,
    (api, { roomTypeId, from, lastNight }) =>
      api.DELETE('/api/roomtypes/{roomTypeId}/prices', {
        params: { path: { roomTypeId }, query: { From: from, To: addDays(lastNight, 1) } },
      }),
    { 400: 'invalidRange' },
  );
}

export async function addMember(_: FormState, formData: FormData) {
  return submit(
    formData,
    memberSchema.safeExtend({ hotelId: id }),
    (api, { hotelId, ...body }) => api.POST('/api/hotels/{hotelId}/members', { params: { path: { hotelId } }, body }),
    { 403: 'ownersOnly', 404: 'userNotFound', 409: 'alreadyMember' },
  );
}

export async function removeMember(_: FormState, formData: FormData): Promise<FormState> {
  const me = await getCurrentUser().catch(() => null);
  const state = await submit(
    formData,
    z.object({ hotelId: id, userId: id }),
    (api, path) => api.DELETE('/api/hotels/{hotelId}/members/{userId}', { params: { path } }),
    { 403: 'ownersOnly', 409: 'lastOwner' },
  );

  // Who left the team may no longer open the property, so do not leave them on its page.
  if (state.saved && formData.get('userId') === me?.id) redirect({ href: '/extranet', locale: await getLocale() });
  return state;
}

export async function checkIn(_: FormState, formData: FormData) {
  return submit(
    formData,
    z.object({ bookingId: id, roomId: id }),
    (api, { bookingId, roomId }) =>
      api.POST('/api/Bookings/{id}/check-in', { params: { path: { id: bookingId } }, body: { roomId } }),
    { 409: 'cannotCheckIn' },
  );
}

export async function checkOut(_: FormState, formData: FormData) {
  return submit(
    formData,
    z.object({ bookingId: id }),
    (api, { bookingId }) => api.POST('/api/Bookings/{id}/check-out', { params: { path: { id: bookingId } } }),
    { 409: 'cannotCheckOut' },
  );
}

export async function confirmBooking(_: FormState, formData: FormData) {
  return submit(
    formData,
    z.object({ bookingId: id }),
    (api, { bookingId }) => api.POST('/api/Bookings/{id}/confirm', { params: { path: { id: bookingId } } }),
    { 403: 'unknown', 409: 'cannotConfirm' },
  );
}

export async function cancelHotelBooking(_: FormState, formData: FormData) {
  return submit(
    formData,
    z.object({ bookingId: id }),
    (api, { bookingId }) => api.POST('/api/Bookings/{id}/cancel', { params: { path: { id: bookingId } } }),
    { 409: 'cannotCancel' },
  );
}
