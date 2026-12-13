import createMiddleware from 'next-intl/middleware';
import type { NextRequest } from 'next/server';

import { routing } from '@/i18n/routing';
import { forwardedFor } from '@/lib/api/client-address';
import { ACCESS_COOKIE, REFRESH_COOKIE, sessionCookies } from '@/lib/auth/cookies';
import { refreshSession } from '@/lib/auth/refresh';

const handleLocale = createMiddleware(routing);

// Server Components cannot set cookies, so an expired access token is replaced here, before rendering.
export default async function proxy(request: NextRequest) {
  const refreshToken = request.cookies.get(REFRESH_COOKIE)?.value;
  const result = refreshToken && !request.cookies.has(ACCESS_COOKIE) ? await refreshSession(refreshToken, forwardedFor(request.headers)) : null;

  // Written to the request first, so that this same request already renders signed in (or out).
  if (result?.status === 'ok') {
    for (const { name, value } of sessionCookies(result.tokens)) request.cookies.set(name, value);
  } else if (result?.status === 'rejected') {
    request.cookies.delete(REFRESH_COOKIE);
  }

  const response = handleLocale(request);

  if (result?.status === 'ok') {
    for (const cookie of sessionCookies(result.tokens)) response.cookies.set(cookie);
    response.headers.set('Cache-Control', 'private, no-store');
  } else if (result?.status === 'rejected') {
    response.cookies.delete(REFRESH_COOKIE);
  }
  return response;
}

export const config = {
  // Everything except Next.js internals, photos and files with an extension.
  matcher: ['/((?!_next|media/|.*\\..*).*)'],
};
