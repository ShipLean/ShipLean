// The Taskboard grid's reads and writes. Move shapes are in core api/taskboardMoves.ts, read models in api/views.ts.
import { useEffect, useMemo } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, isStateLocked } from '@shiplean/core/api/client';
import { noFeatureBoardMovesPath } from '@shiplean/core/api/noFeatureBoard';
import type { WorkItemTypeId } from '@shiplean/core/api/refs';
import type {
  MoveMethod,
  TaskboardGrouping,
  TaskboardMoveRequest,
  TaskboardMoveResultDto,
  TaskboardMoveRow,
} from '@shiplean/core/api/taskboardMoves';
import type { TaskboardViewDto } from '@shiplean/core/api/views';
import {
  conflictOf,
  type WorkItemChanges,
  type WorkItemCreate,
  type WriteResult,
} from '@shiplean/core/api/workItems';
import { showToast } from '../../components/toastStore';
import { useLockedToast } from '../agentPanel/useLockedToast';
import { registerInvalidation } from '../../realtime';
import { fetchPreference, preferenceKey } from '../../queries/shared';
import { scopeId, type TaskboardScope } from './taskboardScope';

export type {
  MoveMethod,
  TaskboardGrouping,
  TaskboardMoveRequest,
  TaskboardMoveResultDto,
  TaskboardMoveRow,
};

export const taskboardPath = (sprintId: string): string => `/api/sprints/${sprintId}/taskboard`;

export const taskboardMovesPath = (scope: TaskboardScope): string => {
  switch (scope.kind) {
    case 'sprint':
      return `${taskboardPath(scope.sprintId)}/moves`;
    case 'feature':
      return `/api/work-items/${scope.featureId}/feature-board/moves`;
    case 'noFeature':
      return noFeatureBoardMovesPath(scope.projectId);
  }
};

const BOARD_KEYS: Record<TaskboardScope['kind'], string> = {
  sprint: 'taskboard',
  feature: 'feature-board',
  noFeature: 'no-feature-board',
};

/** The query key of the board's view: the Taskboard's, the Feature board's or the No Feature board's. */
export const taskboardKey = (projectId: string, scope: TaskboardScope) =>
  ['projects', projectId, BOARD_KEYS[scope.kind], scopeId(scope)] as const;

/** The key of the Taskboard's move mutations: while one is in flight the board is not refetched (the last move to settle does that). */
export const taskboardMoveKey = (projectId: string, scope: TaskboardScope) =>
  ['projects', projectId, `${BOARD_KEYS[scope.kind]}-move`, scopeId(scope)] as const;

// The events that change what a board (the Taskboard or the Feature board) shows. Own writes invalidate directly (a tab ignores its own events).
export const TASKBOARD_EVENTS = [
  'workItemCreated',
  'workItemUpdated',
  'workItemMoved',
  'workItemReordered',
  'workItemRemoved',
  'boardSettingsChanged',
  'sprintChanged',
  'statesChanged',
  'projectChanged',
  // A lock starts, changes its phase or ends. agentSessionChanged fires on every line an agent writes, so it stays out.
  'stateLockChanged',
] as const;

/** The Taskboard read model, refetched on the project's work item, sprint, state and board settings events. */
export function useTaskboard(projectId: string, sprintId: string) {
  const scope = useMemo<TaskboardScope>(() => ({ kind: 'sprint', sprintId }), [sprintId]);
  useTaskboardRefetch(projectId, scope);
  return useQuery({
    queryKey: taskboardKey(projectId, scope),
    queryFn: () => api.get<TaskboardViewDto>(taskboardPath(sprintId)),
  });
}

/** Refetches a board's view on the project's events. `scope` is undefined while the board does not know it yet. */
export function useTaskboardRefetch(projectId: string, scope: TaskboardScope | undefined) {
  const queryClient = useQueryClient();
  useEffect(() => {
    if (!scope) return;
    const refetch = () => {
      // A refetch now would show the board without the move still on its way: the last move to settle refetches.
      if (queryClient.isMutating({ mutationKey: taskboardMoveKey(projectId, scope) }) > 0) return;
      void queryClient.invalidateQueries({ queryKey: taskboardKey(projectId, scope) });
    };
    const unregister = TASKBOARD_EVENTS.map((type) => registerInvalidation(type, refetch));
    return () => unregister.forEach((off) => off());
  }, [projectId, scope, queryClient]);
}

/** Creates a work item on a board: a task under its row's story or bug, or a story or bug put in the sprint (sprint scope), under the Feature (Feature scope) or nowhere (no Feature). Only the sprint's board puts anything in a sprint. */
export function useCreateOnTaskboard(projectId: string, scope: TaskboardScope) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (create: { type: WorkItemTypeId; title: string; parentId: string | null }) =>
      api.post<WriteResult>('/api/work-items', {
        projectId,
        type: create.type,
        title: create.title,
        // A story or bug added on a Feature board goes under the Feature.
        parentId: create.parentId ?? (scope.kind === 'feature' ? scope.featureId : null),
        // A task under a story belongs to the sprint through its parent; a story or bug is put in the board's sprint.
        sprintId: create.parentId === null && scope.kind === 'sprint' ? scope.sprintId : null,
        changes: null,
      } satisfies WorkItemCreate),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: taskboardKey(projectId, scope) }),
  });
}

const NO_CHANGES: WorkItemChanges = {
  title: null,
  description: null,
  acceptanceCriteria: null,
  reproSteps: null,
  severity: null,
  state: null,
  assignee: null,
  sprint: null,
  priority: null,
  points: null,
  parent: null,
  tags: null,
  addLinks: [],
  removeLinkIds: [],
};

/** Sets a story's or bug's state from its row header. */
export function useSetParentState(projectId: string, scope: TaskboardScope) {
  const queryClient = useQueryClient();
  const lockedToast = useLockedToast();
  return useMutation({
    mutationFn: (change: { id: string; key: string; revision: number; stateId: string }) =>
      api.patch<WriteResult>(`/api/work-items/${encodeURIComponent(change.id)}`, {
        expectedRevision: change.revision,
        changes: { ...NO_CHANGES, state: { value: change.stateId } },
      }),
    onError: (error, change) => {
      // The page had not heard of the lock yet: the server's words say who holds the state.
      if (isStateLocked(error)) {
        lockedToast(change.key, error.message);
        return;
      }
      showToast(
        conflictOf(error)
          ? `${change.key} was changed by someone else, so its state stayed as it was.`
          : `${change.key} could not change state.`,
        { tone: 'warn' },
      );
    },
    onSettled: () => queryClient.invalidateQueries({ queryKey: taskboardKey(projectId, scope) }),
  });
}

// The saved preference `view:taskboard`: how the rows are grouped (nothing saved = Stories).
export interface TaskboardViewPreference {
  groupBy?: TaskboardGrouping;
}

const VIEW_KEY = 'view:taskboard';
export const taskboardViewKey = preferenceKey(VIEW_KEY);

/** The signed-in user's `view:taskboard` preference and a saver for the grouping. */
export function useTaskboardGrouping() {
  const queryClient = useQueryClient();
  const query = useQuery({
    queryKey: taskboardViewKey,
    queryFn: () => fetchPreference(VIEW_KEY, {}),
  });
  const save = useMutation({
    mutationFn: (next: TaskboardViewPreference) =>
      api.put<void>(`/api/me/preferences/${encodeURIComponent(VIEW_KEY)}`, next),
    onError: () => queryClient.invalidateQueries({ queryKey: taskboardViewKey }),
  });
  const saved = (query.data as TaskboardViewPreference | undefined)?.groupBy;
  // The choice shows at once; a failed save puts the saved value back.
  function setGrouping(groupBy: TaskboardGrouping) {
    const next: TaskboardViewPreference = { ...(query.data as TaskboardViewPreference), groupBy };
    queryClient.setQueryData(taskboardViewKey, next);
    save.mutate(next);
  }
  const grouping: TaskboardGrouping = saved === 'people' ? 'people' : 'stories';
  return { loaded: !query.isPending, grouping, setGrouping };
}
