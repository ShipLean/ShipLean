import type { QueryClient } from '@tanstack/react-query';

// Token sums include an item all the way up, so after a write to one the other item pages (the one under a modal too) are
// read again: a tab ignores its own events.
export function invalidateOtherItems(queryClient: QueryClient, projectId: string, itemKey: string) {
  return queryClient.invalidateQueries({
    queryKey: ['projects', projectId, 'work-items'],
    // Only the items themselves (workItemKey): what hangs off one (asks, comments, history) has a longer key.
    predicate: (query) => query.queryKey.length === 4 && query.queryKey[3] !== itemKey,
  });
}
