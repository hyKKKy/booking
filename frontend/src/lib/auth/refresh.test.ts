import { afterEach, describe, expect, it, vi } from 'vitest';

import { refreshSession } from './refresh';

const tokens = { accessToken: 'a2', refreshToken: 'r2', expiresIn: 900 };

function respondWith(status: number, body: unknown = tokens) {
  const fetch = vi.fn().mockImplementation(async () => new Response(JSON.stringify(body), { status }));
  vi.stubGlobal('fetch', fetch);
  return fetch;
}

afterEach(() => vi.unstubAllGlobals());

// Each test uses its own token, because results are remembered per token.
describe('refreshSession', () => {
  it('sends a token once however many requests ask at the same time', async () => {
    const fetch = respondWith(200);

    const results = await Promise.all([refreshSession('burst'), refreshSession('burst'), refreshSession('burst')]);

    expect(fetch).toHaveBeenCalledTimes(1);
    expect(results).toEqual(Array(3).fill({ status: 'ok', tokens }));
  });

  it('gives a late request the same new tokens instead of reusing the old one', async () => {
    const fetch = respondWith(200);

    await refreshSession('late');
    await refreshSession('late');

    expect(fetch).toHaveBeenCalledTimes(1);
  });

  it('forgets the result after ten seconds, so a later reuse reaches the API', async () => {
    vi.useFakeTimers();
    const fetch = respondWith(200);

    await refreshSession('expiring');
    await vi.advanceTimersByTimeAsync(10_000);
    await refreshSession('expiring');

    expect(fetch).toHaveBeenCalledTimes(2);
    vi.useRealTimers();
  });

  it('reports a rejected token', async () => {
    respondWith(401, {});

    expect(await refreshSession('used')).toEqual({ status: 'rejected' });
  });

  it.each([429, 500, 503])('keeps the session and tries again after a %i', async (status) => {
    const fetch = respondWith(status, {});

    expect(await refreshSession(`busy-${status}`)).toEqual({ status: 'unavailable' });
    await refreshSession(`busy-${status}`);

    expect(fetch).toHaveBeenCalledTimes(2);
  });

  it('keeps the session when the API cannot be reached', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('fetch failed')));

    expect(await refreshSession('offline')).toEqual({ status: 'unavailable' });
  });
});
