import type { QueryClient, QueryKey } from '@tanstack/react-query';
import { registerInvalidation } from '../realtime';

/**
 * Refetches the queries under a key on each of the project's events of these types (a tab ignores its own events).
 * At most one refetch is in flight and one queued: a bulk move by a teammate is many events, and they cost two reads.
 * Returns the unregister, for an effect's cleanup.
 */
export function refetchOnEvents(
  queryClient: QueryClient,
  events: readonly Parameters<typeof registerInvalidation>[0][],
  queryKey: QueryKey,
) {
  let inFlight = false;
  let queued = false;
  const refetch = () => {
    if (inFlight) {
      queued = true;
      return;
    }
    inFlight = true;
    void queryClient.invalidateQueries({ queryKey }).finally(() => {
      inFlight = false;
      if (!queued) return;
      queued = false;
      refetch();
    });
  };
  const unregister = events.map((type) => registerInvalidation(type, refetch));
  return () => unregister.forEach((off) => off());
}
