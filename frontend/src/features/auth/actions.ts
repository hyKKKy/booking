'use server';

import { getLocale } from 'next-intl/server';

import { redirect } from '@/i18n/navigation';
import { apiClient } from '@/lib/api/client';
import { errorKey, type ErrorKey } from '@/lib/api/errors';
import { safeReturnTo } from '@/lib/auth/return-to';
import { endSession, getRefreshToken, startSession } from '@/lib/auth/session';

import { loginSchema, registerSchema, type AuthErrorKey } from './schemas';

export type AuthState = {
  error?: ErrorKey;
  fieldErrors?: Partial<Record<'name' | 'email' | 'password', AuthErrorKey>>;
  // Returned so that a failed attempt does not clear the form. The password is never sent back.
  values?: { name?: string; email?: string };
};

function fieldErrors(issues: { path: PropertyKey[]; message: string }[]): AuthState['fieldErrors'] {
  return Object.fromEntries(issues.map((issue) => [issue.path[0], issue.message]));
}

async function signIn(email: string, password: string): Promise<ErrorKey | null> {
  const api = await apiClient();
  const { data, response } = await api.POST('/api/Auth/login', { body: { email, password } });
  if (!data) return errorKey(response.status, { 400: 'invalidCredentials', 401: 'invalidCredentials' });

  await startSession({
    accessToken: data.accessToken,
    refreshToken: data.refreshToken,
    expiresIn: Number(data.expiresIn),
  });
  return null;
}

export async function login(_: AuthState, formData: FormData): Promise<AuthState> {
  const input = Object.fromEntries(formData);
  const values = { email: String(input.email ?? '') };
  const parsed = loginSchema.safeParse(input);
  if (!parsed.success) return { fieldErrors: fieldErrors(parsed.error.issues), values };

  const error = await signIn(parsed.data.email, parsed.data.password);
  if (error) return { error, values };

  return redirect({ href: safeReturnTo(input.returnTo), locale: await getLocale() });
}

export async function register(_: AuthState, formData: FormData): Promise<AuthState> {
  const input = Object.fromEntries(formData);
  const values = { name: String(input.name ?? ''), email: String(input.email ?? '') };
  const parsed = registerSchema.safeParse(input);
  if (!parsed.success) return { fieldErrors: fieldErrors(parsed.error.issues), values };

  const api = await apiClient();
  const { error, response } = await api.POST('/api/Auth/register', { body: parsed.data });
  if (!response.ok) {
    // The one rule the browser cannot check: the API's list of common passwords.
    const rejected = (error as { errors?: Record<string, string[]> } | undefined)?.errors;
    if (response.status === 400 && rejected?.Password) return { fieldErrors: { password: 'passwordRejected' }, values };
    return { error: errorKey(response.status, { 409: 'emailTaken' }), values };
  }

  const locale = await getLocale();
  const returnTo = safeReturnTo(input.returnTo);
  // The account exists now; if signing in fails, the sign-in page is the place to try again.
  if (await signIn(parsed.data.email, parsed.data.password)) {
    return redirect({ href: { pathname: '/login', query: { returnTo } }, locale });
  }
  return redirect({ href: returnTo, locale });
}

export async function logout() {
  const refreshToken = await getRefreshToken();
  if (refreshToken) {
    const api = await apiClient();
    // The cookies are removed even if the API cannot be reached.
    await api.POST('/api/Auth/logout', { body: { refreshToken } }).catch(() => undefined);
  }
  await endSession();
  redirect({ href: '/', locale: await getLocale() });
}
