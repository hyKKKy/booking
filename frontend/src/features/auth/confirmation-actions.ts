'use server';

import { refresh } from 'next/cache';
import { getLocale } from 'next-intl/server';

import { apiClient } from '@/lib/api/client';
import { errorKey, type ErrorKey } from '@/lib/api/errors';
import { redirectToLogin } from '@/lib/auth/session';

import { confirmationToken } from './schemas';

export type ConfirmationState = { done?: boolean; error?: ErrorKey };

export async function sendConfirmation(): Promise<ConfirmationState> {
  const api = await apiClient();
  const { response } = await api.POST('/api/Auth/email-confirmation');
  if (response.status === 401) redirectToLogin(await getLocale(), '/');
  if (!response.ok) return { error: errorKey(response.status, { 409: 'emailLimit' }) };
  return { done: true };
}

export async function confirmEmail(_: ConfirmationState, formData: FormData): Promise<ConfirmationState> {
  const token = confirmationToken.safeParse(formData.get('token'));
  if (!token.success) return { error: 'confirmationInvalid' };

  const api = await apiClient();
  const { response } = await api.POST('/api/Auth/email-confirmation/confirm', { body: { token: token.data } });
  if (response.status === 401) redirectToLogin(await getLocale(), '/confirm-email');
  if (!response.ok) return { error: errorKey(response.status, { 400: 'confirmationInvalid' }) };

  // The header stops asking.
  refresh();
  return { done: true };
}
