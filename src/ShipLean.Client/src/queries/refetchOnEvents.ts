import type { QueryClient, QueryKey } from '@tanstack/react-query';
import type { ProjectEvent } from '@shiplean/core/api/events';
import { registerInvalidation } from '../realtime';

/**
 * Refetches the queries under a key on each of the project's events of these types (a tab ignores its own events).
 * At most one refetch is in flight and one queued: a bulk move by a teammate is many events, and they cost two reads.
 * An event during a query's first read queues another: an invalidate only joins that read, which may be older than the
 * change. `wanted` leaves events out. Returns the unregister, for an effect's cleanup.
 */
export function refetchOnEvents(
  queryClient: QueryClient,
  events: readonly Parameters<typeof registerInvalidation>[0][],
  queryKey: QueryKey,
  wanted?: (event: ProjectEvent) => boolean,
) {
  let inFlight = false;
  let queued = false;
  const refetch = () => {
    if (inFlight) {
      queued = true;
      return;
    }
    inFlight = true;
    queued = queryClient
      .getQueryCache()
      .findAll({ queryKey, type: 'active' })
      .some(({ state }) => state.data === undefined && state.fetchStatus === 'fetching');
    void queryClient.invalidateQueries({ queryKey }).finally(() => {
      inFlight = false;
      if (!queued) return;
      queued = false;
      refetch();
    });
  };
  const unregister = events.map((type) =>
    registerInvalidation(type, (event) => {
      if (wanted === undefined || wanted(event)) refetch();
    }),
  );
  return () => unregister.forEach((off) => off());
}
