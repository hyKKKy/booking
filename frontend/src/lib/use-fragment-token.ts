'use client';

import { useEffect, useState } from 'react';

/**
 * The token of a link from an email. It arrives after "#", which browsers never send to a server, so it
 * stays out of request logs. It is kept for this tab, so that it survives signing in or signing up.
 * `undefined` until the address has been read, `null` when there is no token.
 */
export function useFragmentToken(storageKey: string) {
  const [token, setToken] = useState<string | null>();

  useEffect(() => {
    function read() {
      const fromLink = new URLSearchParams(window.location.hash.slice(1)).get('token');
      if (fromLink) {
        sessionStorage.setItem(storageKey, fromLink);
        window.history.replaceState(null, '', window.location.pathname);
      }
      setToken(sessionStorage.getItem(storageKey));
    }

    read();
    // Another link opened in the same tab changes only the fragment.
    window.addEventListener('hashchange', read);
    return () => window.removeEventListener('hashchange', read);
  }, [storageKey]);

  return token;
}
