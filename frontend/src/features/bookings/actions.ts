'use server';

import { refresh } from 'next/cache';
import { redirect as redirectExternal } from 'next/navigation';
import { getLocale } from 'next-intl/server';
import { z } from 'zod';

import { redirect } from '@/i18n/navigation';
import { apiClient } from '@/lib/api/client';
import { createBookingErrorKey, errorKey, type ErrorKey } from '@/lib/api/errors';
import { redirectToLogin } from '@/lib/auth/session';
import { isDate } from '@/lib/dates';
import { isGuid } from '@/lib/guid';
import { isPaymentTestMode } from '@/lib/payments';

export type ActionState = { error?: ErrorKey };

const id = z.string().refine(isGuid);
const createSchema = z.object({
  roomTypeId: id,
  checkIn: z.string().refine(isDate),
  checkOut: z.string().refine(isDate),
  guests: z.coerce.number().int().min(1),
  expectedTotal: z.coerce.number().positive(),
});

export async function createBooking(_: ActionState, formData: FormData): Promise<ActionState> {
  const parsed = createSchema.safeParse(Object.fromEntries(formData));
  if (!parsed.success) return { error: 'unknown' };

  const { guests, ...body } = parsed.data;
  const api = await apiClient();
  const { data, error, response } = await api.POST('/api/Bookings', { body });
  const locale = await getLocale();

  if (data) return redirect({ href: `/bookings/${data.id}`, locale });
  if (response.status === 401) {
    const query = new URLSearchParams({
      roomTypeId: body.roomTypeId,
      checkIn: body.checkIn,
      checkOut: body.checkOut,
      guests: String(guests),
    });
    redirectToLogin(locale, `/checkout?${query}`);
  }

  // Renders the page again, so a changed price or a sold-out room is what the guest sees next.
  refresh();
  return { error: createBookingErrorKey(response.status, error) };
}

export async function payBooking(_: ActionState, formData: FormData): Promise<ActionState> {
  const bookingId = id.safeParse(formData.get('bookingId'));
  if (!bookingId.success) return { error: 'unknown' };

  const api = await apiClient();
  const params = { path: { bookingId: bookingId.data } };
  const fail = async (status: number): Promise<ActionState> => {
    if (status === 401) redirectToLogin(await getLocale(), `/bookings/${bookingId.data}`);
    refresh();
    return { error: errorKey(status, { 409: 'cannotPay' }) };
  };

  if (isPaymentTestMode()) {
    const { response } = await api.POST('/api/dev/bookings/{bookingId}/pay', { params });
    if (!response.ok) return fail(response.status);
    refresh();
    return {};
  }

  const { data, response } = await api.POST('/api/bookings/{bookingId}/payment', { params });
  if (!data) return fail(response.status);
  if (!data.checkoutUrl?.startsWith('https://')) return { error: 'unknown' };
  return redirectExternal(data.checkoutUrl);
}

export async function cancelBooking(_: ActionState, formData: FormData): Promise<ActionState> {
  const bookingId = id.safeParse(formData.get('bookingId'));
  if (!bookingId.success) return { error: 'unknown' };

  const api = await apiClient();
  const { response } = await api.POST('/api/Bookings/{id}/cancel', { params: { path: { id: bookingId.data } } });
  if (response.status === 401) redirectToLogin(await getLocale(), `/bookings/${bookingId.data}`);

  refresh();
  return response.ok ? {} : { error: errorKey(response.status, { 409: 'cannotCancel' }) };
}
