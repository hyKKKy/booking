'use server';

import { refresh } from 'next/cache';
import { getLocale } from 'next-intl/server';

import { apiClient } from '@/lib/api/client';
import { errorKey, type ErrorKey } from '@/lib/api/errors';
import { redirectToLogin } from '@/lib/auth/session';
import { isGuid } from '@/lib/guid';

export type FavoriteState = { error?: ErrorKey };

/** One form for both directions: `saved` is what the guest sees now, and the action flips it. */
export async function toggleFavorite(_: FavoriteState, formData: FormData): Promise<FavoriteState> {
  const hotelId = String(formData.get('hotelId') ?? '');
  if (!isGuid(hotelId)) return { error: 'unknown' };
  const save = formData.get('saved') !== 'true';

  const api = await apiClient();
  const params = { params: { path: { hotelId } } };
  const { response } = save ? await api.PUT('/api/favorites/{hotelId}', params) : await api.DELETE('/api/favorites/{hotelId}', params);
  if (response.status === 401) redirectToLogin(await getLocale(), `/properties/${hotelId}`);
  if (!response.ok) return { error: errorKey(response.status, { 409: 'favoritesFull' }) };

  refresh();
  return {};
}
