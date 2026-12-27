'use server';

import { refresh } from 'next/cache';
import { getLocale } from 'next-intl/server';
import { z } from 'zod';

import { apiClient } from '@/lib/api/client';
import { errorKey, type ErrorKey } from '@/lib/api/errors';
import { redirectToLogin } from '@/lib/auth/session';
import { isGuid } from '@/lib/guid';

export type ReviewState = { error?: ErrorKey; invalid?: boolean };

// Mirrors the API's limits (Common/ValidationLimits.cs, ReviewLimits).
const schema = z.object({
  bookingId: z.string().refine(isGuid),
  rating: z.coerce.number().int().min(1).max(5),
  comment: z.string().trim().max(1000).optional(),
});

export async function submitReview(_: ReviewState, formData: FormData): Promise<ReviewState> {
  const parsed = schema.safeParse(Object.fromEntries(formData));
  if (!parsed.success) return { invalid: true };

  const { bookingId, ...body } = parsed.data;
  const api = await apiClient();
  const { response } = await api.POST('/api/bookings/{bookingId}/review', {
    params: { path: { bookingId } },
    body: { ...body, comment: body.comment || null },
  });
  if (response.status === 401) redirectToLogin(await getLocale(), `/bookings/${bookingId}`);
  if (!response.ok) return { error: errorKey(response.status, { 403: 'ownHotelReview', 409: 'alreadyReviewed' }) };

  // The page shows the review in place of the form.
  refresh();
  return {};
}
