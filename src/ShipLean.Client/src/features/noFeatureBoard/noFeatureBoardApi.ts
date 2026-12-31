import { useQuery } from '@tanstack/react-query';
import { useMemo } from 'react';
import { getNoFeatureBoard } from '@shiplean/core/api/noFeatureBoard';
import { taskboardKey, useTaskboardRefetch } from '../taskboard/taskboardApi';
import type { TaskboardScope } from '../taskboard/taskboardScope';

/** The No Feature board's read model, refetched on the Taskboard's events (not while a move is in flight). */
export function useNoFeatureBoard(projectId: string) {
  const scope = useMemo<TaskboardScope>(() => ({ kind: 'noFeature', projectId }), [projectId]);
  useTaskboardRefetch(projectId, scope);
  const query = useQuery({
    queryKey: taskboardKey(projectId, scope),
    queryFn: () => getNoFeatureBoard(projectId),
  });
  return { query, scope };
}
