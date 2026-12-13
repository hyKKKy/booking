'use server';

import { refresh } from 'next/cache';
import { getLocale } from 'next-intl/server';
import { z } from 'zod';

import { redirect } from '@/i18n/navigation';
import { apiClient } from '@/lib/api/client';
import { ApiError, errorKey, isEmailNotConfirmed, type ErrorKey } from '@/lib/api/errors';
import { getCurrentUser, previewInvitation, type InvitationPreview } from '@/lib/api/partner-queries';
import { redirectToLogin } from '@/lib/auth/session';
import { addDays } from '@/lib/dates';
import { isGuid } from '@/lib/guid';

import {
  hotelSchema,
  invitationToken,
  inviteSchema,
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
  /** A new invitation, to be copied and sent. */
  invitePath?: string;
  /** Whether it also went to the person by email. */
  emailed?: boolean;
};

type Api = Awaited<ReturnType<typeof apiClient>>;
type Specific = Partial<Record<number, ErrorKey>>;

const id = z.string().refine(isGuid);

function read(formData: FormData) {
  return Object.fromEntries([...formData].filter((entry): entry is [string, string] => typeof entry[1] === 'string'));
}

async function failure(status: number, specific: Specific, returnTo = '/extranet'): Promise<ErrorKey> {
  if (status === 401) redirectToLogin(await getLocale(), returnTo);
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
  const { data, error, response } = await api.POST('/api/Hotels', { body: input });
  if (!data) {
    if (isEmailNotConfirmed(error)) return { error: 'emailNotConfirmed', values };
    return { error: await failure(response.status, { 409: 'tooManyPending' }), values };
  }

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

export async function inviteMember(_: FormState, formData: FormData): Promise<FormState> {
  const { input, values, refused } = validate(formData, inviteSchema.safeExtend({ hotelId: id }));
  if (refused) return refused;

  const { hotelId, ...body } = input;
  const api = await apiClient();
  const { data, error, response } = await api.POST('/api/hotels/{hotelId}/invitations', {
    params: { path: { hotelId } },
    body,
  });
  if (!data) {
    if (isEmailNotConfirmed(error)) return { error: 'emailNotConfirmed', values };
    return { error: await failure(response.status, { 403: 'ownersOnly', 409: 'inviteRefused' }), values };
  }

  refresh();
  // The token cannot be read again, so it goes to the owner now, as a link to pass on.
  return {
    saved: true,
    invitePath: `/${await getLocale()}/invitations#token=${data.token}`,
    emailed: data.emailSent === true,
  };
}

export async function revokeInvitation(_: FormState, formData: FormData) {
  const state = await submit(
    formData,
    z.object({ hotelId: id, invitationId: id }),
    (api, path) => api.DELETE('/api/hotels/{hotelId}/invitations/{invitationId}', { params: { path } }),
    { 403: 'ownersOnly' },
  );
  // Accepted or replaced in the meantime: show the list as it is now.
  if (state.error) refresh();
  return state;
}

export type InvitationLookup = { invitation?: InvitationPreview | null; error?: ErrorKey };

/** Called by the invitation page, which is the only one that can read the token from the address. */
export async function lookUpInvitation(value: string): Promise<InvitationLookup> {
  const token = invitationToken.safeParse(value);
  if (!token.success) return { invitation: null };

  try {
    return { invitation: await previewInvitation(token.data) };
  } catch (error) {
    if (!(error instanceof ApiError)) throw error;
    return { error: await failure(error.status, {}, '/invitations') };
  }
}

export async function acceptInvitation(_: FormState, formData: FormData): Promise<FormState> {
  const token = invitationToken.safeParse(formData.get('token'));
  if (!token.success) return { error: 'invitationInvalid' };

  const api = await apiClient();
  const { data, error, response } = await api.POST('/api/invitations/accept', { body: { token: token.data } });
  if (!data) {
    if (isEmailNotConfirmed(error)) return { error: 'emailNotConfirmed' };
    return { error: await failure(response.status, { 404: 'invitationInvalid' }, '/invitations') };
  }

  return redirect({ href: `/extranet/properties/${data.hotelId}/bookings`, locale: await getLocale() });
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
