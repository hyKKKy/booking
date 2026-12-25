'use server';

import { getLocale } from 'next-intl/server';

import { apiClient } from '@/lib/api/client';
import { errorKey, type ErrorKey } from '@/lib/api/errors';
import { redirectToLogin, startSession } from '@/lib/auth/session';

import { changeSchema, forgotSchema, resetSchema, type AuthErrorKey } from './schemas';

export type PasswordState = {
  done?: boolean;
  error?: ErrorKey;
  fieldErrors?: Partial<Record<'email' | 'password' | 'currentPassword' | 'newPassword', AuthErrorKey>>;
  // Returned so that a failed attempt does not clear the form. Passwords are never sent back.
  values?: { email?: string };
};

function fieldErrors(issues: { path: PropertyKey[]; message: string }[]): PasswordState['fieldErrors'] {
  return Object.fromEntries(issues.map((issue) => [issue.path[0], issue.message]));
}

/** The one rule the browser cannot check: the API's list of common passwords. */
function rejectedPassword(problem: unknown) {
  const errors = (problem as { errors?: Record<string, string[]> } | undefined)?.errors;
  return Boolean(errors?.NewPassword);
}

export async function requestPasswordReset(_: PasswordState, formData: FormData): Promise<PasswordState> {
  const values = { email: String(formData.get('email') ?? '') };
  const parsed = forgotSchema.safeParse(Object.fromEntries(formData));
  if (!parsed.success) return { fieldErrors: fieldErrors(parsed.error.issues), values };

  const api = await apiClient();
  const { response } = await api.POST('/api/Auth/forgot-password', { body: { email: parsed.data.email } });
  // The API answers the same for every address, so the page does too.
  if (!response.ok) return { error: errorKey(response.status), values };
  return { done: true, values };
}

export async function resetPassword(_: PasswordState, formData: FormData): Promise<PasswordState> {
  const parsed = resetSchema.safeParse(Object.fromEntries(formData));
  if (!parsed.success) {
    const issues = parsed.error.issues;
    // A token that is not ours cannot be right; there is no field for it.
    if (issues.some((issue) => issue.path[0] === 'token')) return { error: 'resetInvalid' };
    return { fieldErrors: fieldErrors(issues) };
  }

  const api = await apiClient();
  const { error, response } = await api.POST('/api/Auth/reset-password', {
    body: { token: parsed.data.token, newPassword: parsed.data.password },
  });
  if (!response.ok) {
    if (response.status === 400 && rejectedPassword(error)) return { fieldErrors: { password: 'passwordRejected' } };
    return { error: errorKey(response.status, { 400: 'resetInvalid' }) };
  }
  return { done: true };
}

export async function changePassword(_: PasswordState, formData: FormData): Promise<PasswordState> {
  const parsed = changeSchema.safeParse(Object.fromEntries(formData));
  if (!parsed.success) return { fieldErrors: fieldErrors(parsed.error.issues) };

  const api = await apiClient();
  const { data, error, response } = await api.POST('/api/Auth/change-password', { body: parsed.data });
  if (response.status === 401) redirectToLogin(await getLocale(), '/account/password');
  if (!data) {
    if (response.status === 400 && rejectedPassword(error)) return { fieldErrors: { newPassword: 'passwordRejected' } };
    return { error: errorKey(response.status, { 400: 'wrongPassword' }) };
  }

  // Every session ended, this one included; the API sent a new one.
  await startSession({
    accessToken: data.accessToken,
    refreshToken: data.refreshToken,
    expiresIn: Number(data.expiresIn),
  });
  return { done: true };
}
