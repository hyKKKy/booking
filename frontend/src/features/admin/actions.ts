'use server';

import { refresh } from 'next/cache';
import { getLocale } from 'next-intl/server';

import type { FormState } from '@/features/extranet/actions';
import { apiClient } from '@/lib/api/client';
import { errorKey } from '@/lib/api/errors';
import { redirectToLogin } from '@/lib/auth/session';
import { isGuid } from '@/lib/guid';

async function moderate(decision: 'approve' | 'suspend', formData: FormData): Promise<FormState> {
  const id = String(formData.get('hotelId'));
  if (!isGuid(id)) return { error: 'unknown' };

  const api = await apiClient();
  const path = decision === 'approve' ? '/api/Hotels/{id}/approve' : '/api/Hotels/{id}/suspend';
  const { response } = await api.POST(path, { params: { path: { id } } });
  if (response.status === 401) redirectToLogin(await getLocale(), '/admin/moderation');

  // Also after a refusal: another admin has decided, and the list should show it.
  refresh();
  return response.ok ? { saved: true } : { error: errorKey(response.status, { 409: 'alreadyDecided' }) };
}

export async function approveHotel(_: FormState, formData: FormData) {
  return moderate('approve', formData);
}

export async function suspendHotel(_: FormState, formData: FormData) {
  return moderate('suspend', formData);
}
