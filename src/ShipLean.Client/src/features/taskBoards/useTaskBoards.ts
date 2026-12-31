import { useEffect } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { getTaskBoards, taskBoardsKeys } from '@shiplean/core/api/taskBoards';
import { refetchOnEvents } from '../../queries/refetchOnEvents';

// The events that change what the list shows: the items, their order, their states and the project's estimate unit.
const TASK_BOARDS_EVENTS = [
  'workItemCreated',
  'workItemUpdated',
  'workItemMoved',
  'workItemReordered',
  'workItemRemoved',
  'statesChanged',
  'projectChanged',
] as const;

/** The Task boards read model, refetched on the project's work item, state and project events. */
export function useTaskBoards(projectId: string) {
  const queryClient = useQueryClient();
  useEffect(
    () => refetchOnEvents(queryClient, TASK_BOARDS_EVENTS, taskBoardsKeys.list(projectId)),
    [projectId, queryClient],
  );
  return useQuery({
    queryKey: taskBoardsKeys.list(projectId),
    queryFn: () => getTaskBoards(projectId),
  });
}
