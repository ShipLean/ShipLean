import { useSyncExternalStore } from 'react';

// The panel becomes sheets at 900px and below (docs/mobile.md), the same break as the `touch:` variant.
const QUERY = '(max-width: 900px)';

function subscribe(listener: () => void): () => void {
  const list = window.matchMedia(QUERY);
  list.addEventListener('change', listener);
  return () => list.removeEventListener('change', listener);
}

export function useTouchLayout(): boolean {
  return useSyncExternalStore(
    subscribe,
    () => window.matchMedia(QUERY).matches,
    () => false,
  );
}
