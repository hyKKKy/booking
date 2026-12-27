import { useSyncExternalStore } from 'react';

const subscribe = () => () => {};

/** False on the server and during hydration, true afterwards: widgets that need JavaScript wait for it. */
export function useHydrated() {
  return useSyncExternalStore(subscribe, () => true, () => false);
}
