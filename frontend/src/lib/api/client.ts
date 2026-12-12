import 'server-only';

import { headers } from 'next/headers';
import createClient from 'openapi-fetch';

import { getAccessToken } from '@/lib/auth/session';

import { apiBaseUrl } from './base-url';
import { forwardedFor } from './client-address';
import type { paths } from './schema';

const TIMEOUT_MS = 10_000;

/** The API client of one request. It runs on the Next.js server only, never in the browser. */
export async function apiClient() {
  const token = await getAccessToken();
  return createClient<paths>({
    baseUrl: apiBaseUrl(),
    headers: { ...forwardedFor(await headers()), ...(token && { Authorization: `Bearer ${token}` }) },
    // Personal and fast-changing data: nothing is cached between users or requests.
    // An API that is down or too slow reads as 503, so callers handle it like any other status.
    fetch: (request) =>
      fetch(request, { cache: 'no-store', signal: AbortSignal.timeout(TIMEOUT_MS) }).catch(
        () => new Response(null, { status: 503 }),
      ),
  });
}
