import { apiBaseUrl } from '@/lib/api/base-url';

import type { Tokens } from './cookies';

export type RefreshResult = { status: 'ok'; tokens: Tokens } | { status: 'rejected' } | { status: 'unavailable' };

// A refresh token works once, and sending it twice ends the whole login. Requests that arrive
// together, or just before the browser has stored the new cookies, therefore share one call.
// This holds within one server process; several instances would need a shared store.
// The memory is short on purpose: while it lasts, the API cannot see that an old token came back.
const RETENTION_MS = 10_000;
// Generous, because an answer lost after the API has rotated the token ends the login on the next try.
const TIMEOUT_MS = 20_000;
const calls = new Map<string, Promise<RefreshResult>>();

export function refreshSession(refreshToken: string, clientHeaders: Record<string, string> = {}): Promise<RefreshResult> {
  const pending = calls.get(refreshToken);
  if (pending) return pending;

  const call = requestRefresh(refreshToken, clientHeaders).then((result) => {
    // A failure to reach the API says nothing about the token, so the next request tries again.
    if (result.status === 'unavailable') calls.delete(refreshToken);
    else setTimeout(() => calls.delete(refreshToken), RETENTION_MS).unref?.();
    return result;
  });
  calls.set(refreshToken, call);
  return call;
}

async function requestRefresh(refreshToken: string, clientHeaders: Record<string, string>): Promise<RefreshResult> {
  try {
    const response = await fetch(`${apiBaseUrl()}/api/auth/refresh`, {
      method: 'POST',
      headers: { ...clientHeaders, 'Content-Type': 'application/json' },
      body: JSON.stringify({ refreshToken }),
      cache: 'no-store',
      signal: AbortSignal.timeout(TIMEOUT_MS),
    });
    if (response.status === 401 || response.status === 400) return { status: 'rejected' };
    if (!response.ok) return { status: 'unavailable' };

    const body = (await response.json()) as Tokens;
    return { status: 'ok', tokens: { ...body, expiresIn: Number(body.expiresIn) } };
  } catch {
    return { status: 'unavailable' };
  }
}
