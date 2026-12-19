import type { Query } from '@tanstack/react-query';
import { realtime } from '../realtime/realtime';

// Project data read within this time is not read again on coming back to the tab while the hub is live. Older data is:
// the labels in it ("2h ago", today's marker) age without any event.
export const FOCUS_FRESH_MS = 5 * 60_000;

// ['projects', projectId, …], the keys the hub's events and a reconnect invalidate. Not the project list, nor a project
// looked up by its key.
const isProjectData = ({ queryKey }: Pick<Query, 'queryKey'>) =>
  queryKey[0] === 'projects' && queryKey.length > 2 && queryKey[1] !== 'by-key';

// The app's one rule for coming back to the tab (the QueryClient default in main.tsx). React Query would read every
// query on screen again; while the hub is live its events already keep project data current.
export function refetchOnFocus(query: Pick<Query, 'queryKey' | 'state'>): boolean {
  const { status, isInvalidated, dataUpdatedAt } = query.state;
  if (!isProjectData(query) || realtime.connectionState.get() !== 'live') return true;
  return status !== 'success' || isInvalidated || Date.now() - dataUpdatedAt >= FOCUS_FRESH_MS;
}
