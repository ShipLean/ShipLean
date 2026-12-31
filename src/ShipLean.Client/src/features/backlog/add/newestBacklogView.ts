import type { QueryClient } from '@tanstack/react-query';
import type { BacklogViewDto } from '@shiplean/core/api/views';
import { backlogRootKey } from '../../../queries/backlogKeys';

// The backlog view read last, to place a new row by. Without sprints a planning read is left out: opening the Planning
// address before the setting is known makes one, and its sections mean nothing.
export function newestBacklogView(
  queryClient: QueryClient,
  projectId: string,
  sprintsOn: boolean,
): BacklogViewDto | undefined {
  return queryClient
    .getQueryCache()
    .findAll({ queryKey: backlogRootKey(projectId) })
    .sort((a, b) => b.state.dataUpdatedAt - a.state.dataUpdatedAt)
    .map((query) => query.state.data as BacklogViewDto | undefined)
    .find((view) => view !== undefined && (sprintsOn || view.mode !== 'planning'));
}
