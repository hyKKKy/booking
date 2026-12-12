import 'server-only';

import type { Locale } from 'next-intl';
import { cookies } from 'next/headers';

import { redirect } from '@/i18n/navigation';
import { ApiError } from '@/lib/api/errors';

import { ACCESS_COOKIE, REFRESH_COOKIE, sessionCookies, type Tokens } from './cookies';

export async function getAccessToken() {
  return (await cookies()).get(ACCESS_COOKIE)?.value;
}

export async function getRefreshToken() {
  return (await cookies()).get(REFRESH_COOKIE)?.value;
}

export async function isSignedIn() {
  return (await getAccessToken()) !== undefined;
}

/** Only for Server Actions and Route Handlers: rendering cannot set cookies. */
export async function startSession(tokens: Tokens) {
  const store = await cookies();
  for (const cookie of sessionCookies(tokens)) store.set(cookie);
}

export async function endSession() {
  const store = await cookies();
  store.delete(ACCESS_COOKIE);
  store.delete(REFRESH_COOKIE);
}

export function redirectToLogin(locale: Locale, returnTo: string): never {
  return redirect({ href: { pathname: '/login', query: { returnTo } }, locale });
}

/** For reads of a signed-in page: the API may reject a token whose cookie is still here. */
export async function signedInRead<T>(read: Promise<T>, locale: Locale, returnTo: string): Promise<T> {
  try {
    return await read;
  } catch (error) {
    if (error instanceof ApiError && error.status === 401) redirectToLogin(locale, returnTo);
    throw error;
  }
}

export async function requireSession(locale: Locale, returnTo: string) {
  if (!(await isSignedIn())) redirectToLogin(locale, returnTo);
}
