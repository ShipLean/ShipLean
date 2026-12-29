import { useEffect } from 'react';
import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  createRitual,
  getRitual,
  getRitualForm,
  getRitualMark,
  getRitualRun,
  listRitualRuns,
  listRituals,
  markRitualRunSeen,
  previewRitualSchedule,
  replyToRitualRun,
  runRitualNow,
  setRitualEnabled,
  stopRitualRun,
  updateRitual,
  type RitualPut,
  type RitualSchedule,
} from '@shiplean/core/api/rituals';
import { registerInvalidation } from '../../realtime';

/** The starter prompts the Rituals empty page offers; `starter` in the new-ritual route's query. */
export type RitualStarterId = 'dependencyCheck' | 'stalePullRequests' | 'backlogTidy';

// Every key sits under ['projects', projectId, ...], so a reconnect refetches them with the project's other queries. No key is
// a prefix of another: the list, the mark, a ritual, its runs and an open run each refetch alone. In particular the open run is
// not under the ritual's key, so reading the ritual again never reads the run.
const root = (projectId: string) => ['projects', projectId, 'rituals'] as const;
export const ritualKeys = {
  list: (projectId: string) => [...root(projectId), 'list'] as const,
  mark: (projectId: string) => [...root(projectId), 'mark'] as const,
  form: (projectId: string, ritualId: string | undefined) =>
    [...root(projectId), 'form', ritualId ?? 'new'] as const,
  one: (projectId: string, ritualId: string) => [...root(projectId), 'one', ritualId] as const,
  runs: (projectId: string, ritualId: string) => [...root(projectId), 'runs', ritualId] as const,
  run: (projectId: string, ritualId: string, runId: string) =>
    [...root(projectId), 'run', ritualId, runId] as const,
};

type Scope = 'list' | 'mark' | 'one' | 'runs' | 'run';

// A teammate, the scheduler or the agent changed a ritual, its runs or a run's session: read what this tab shows again. This
// tab's own writes invalidate directly, and the event of its own request never arrives here. The list and the mark show every
// ritual (no `ritualId`); the others only the event's own. The read in flight is cancelled first: an invalidate during the first
// read (no data yet) joins that read, which may have read before the change, and the event would be lost. The invalidate then
// joins a refetch in flight, so the observers of one key share one read per event (see useRetroQueries.ts).
function useRefetchOnChange(
  scope: Scope,
  projectId: string,
  ritualId?: string,
  runId?: string,
  active = true,
) {
  const queryClient = useQueryClient();
  useEffect(() => {
    if (!active) return undefined;
    return registerInvalidation('ritualChanged', (event) => {
      if (ritualId !== undefined && event.ritualId !== ritualId) return;
      const queryKey =
        scope === 'list'
          ? ritualKeys.list(projectId)
          : scope === 'mark'
            ? ritualKeys.mark(projectId)
            : scope === 'one'
              ? ritualKeys.one(projectId, ritualId ?? '')
              : scope === 'runs'
                ? ritualKeys.runs(projectId, ritualId ?? '')
                : ritualKeys.run(projectId, ritualId ?? '', runId ?? '');
      void queryClient
        .cancelQueries({ queryKey, exact: true })
        .then(() =>
          queryClient.invalidateQueries({ queryKey, exact: true }, { cancelRefetch: false }),
        );
    });
  }, [queryClient, scope, projectId, ritualId, runId, active]);
}

/** The project's rituals. */
export function useRituals(projectId: string) {
  useRefetchOnChange('list', projectId);
  return useQuery({
    queryKey: ritualKeys.list(projectId),
    queryFn: () => listRituals(projectId),
  });
}

/** How many rituals need attention, for the mark on the menu item. Pass `enabled` false while Rituals is off. */
export function useRitualMark(projectId: string, enabled = true) {
  useRefetchOnChange('mark', projectId, undefined, undefined, enabled);
  return useQuery({
    queryKey: ritualKeys.mark(projectId),
    queryFn: () => getRitualMark(projectId),
    enabled,
  });
}

/** One ritual. A change to another ritual doesn't read it. */
export function useRitual(projectId: string, ritualId: string) {
  useRefetchOnChange('one', projectId, ritualId);
  return useQuery({
    queryKey: ritualKeys.one(projectId, ritualId),
    queryFn: () => getRitual(projectId, ritualId),
  });
}

/** The form's read: choices, the zone and, for an edit, the ritual. Not live: a form being edited must not change under the person. */
export function useRitualForm(projectId: string, ritualId: string | undefined) {
  return useQuery({
    queryKey: ritualKeys.form(projectId, ritualId),
    queryFn: () => getRitualForm(projectId, ritualId),
    staleTime: 0,
    gcTime: 0,
  });
}

/** A ritual's runs, newest first, 20 a page. */
export function useRitualRuns(projectId: string, ritualId: string) {
  useRefetchOnChange('runs', projectId, ritualId);
  return useInfiniteQuery({
    queryKey: ritualKeys.runs(projectId, ritualId),
    queryFn: ({ pageParam }) => listRitualRuns(projectId, ritualId, pageParam),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (page) => page.nextBefore ?? undefined,
  });
}

/** The open run; nothing is read while no run is open. */
export function useRitualRun(projectId: string, ritualId: string, runId: string | undefined) {
  useRefetchOnChange('run', projectId, ritualId, runId, runId !== undefined);
  return useQuery({
    queryKey: ritualKeys.run(projectId, ritualId, runId ?? ''),
    queryFn: () => getRitualRun(projectId, ritualId, runId ?? ''),
    enabled: runId !== undefined,
  });
}

/** Previews a schedule. Each answer replaces the last; the caller sends the picker's current value. */
export function usePreviewSchedule(projectId: string) {
  return useMutation({
    mutationFn: (schedule: RitualSchedule) => previewRitualSchedule(projectId, schedule),
  });
}

// Each write reads again what it changed (this tab's own events never arrive).
function useInvalidate(projectId: string) {
  const client = useQueryClient();
  return (ritualId: string | undefined, runId?: string) =>
    Promise.all([
      client.invalidateQueries({ queryKey: ritualKeys.list(projectId), exact: true }),
      client.invalidateQueries({ queryKey: ritualKeys.mark(projectId), exact: true }),
      ...(ritualId === undefined
        ? []
        : [
            client.invalidateQueries({
              queryKey: ritualKeys.one(projectId, ritualId),
              exact: true,
            }),
            client.invalidateQueries({
              queryKey: ritualKeys.runs(projectId, ritualId),
              exact: true,
            }),
          ]),
      ...(ritualId === undefined || runId === undefined
        ? []
        : [
            client.invalidateQueries({
              queryKey: ritualKeys.run(projectId, ritualId, runId),
              exact: true,
            }),
          ]),
    ]);
}

export function useCreateRitual(projectId: string) {
  const invalidate = useInvalidate(projectId);
  return useMutation({
    mutationFn: (body: RitualPut) => createRitual(projectId, body),
    onSuccess: (created) => invalidate(created.id),
  });
}

export function useUpdateRitual(projectId: string, ritualId: string) {
  const invalidate = useInvalidate(projectId);
  return useMutation({
    mutationFn: (body: RitualPut) => updateRitual(projectId, ritualId, body),
    onSuccess: () => invalidate(ritualId),
  });
}

export function useSetRitualEnabled(projectId: string, ritualId: string) {
  const invalidate = useInvalidate(projectId);
  return useMutation({
    mutationFn: (enabled: boolean) => setRitualEnabled(projectId, ritualId, enabled),
    onSuccess: () => invalidate(ritualId),
  });
}

/** Run now. A refusal (`conflict`, `blocked`, `rate_limited`) still reads again: the screen may be out of date. */
export function useRunRitualNow(projectId: string, ritualId: string) {
  const invalidate = useInvalidate(projectId);
  return useMutation({
    mutationFn: () => runRitualNow(projectId, ritualId),
    onSuccess: (started) => invalidate(ritualId, started.runId),
    onError: () => invalidate(ritualId),
  });
}

/** Opening a run marks it and every older run of the ritual as seen, so the mark and the runs change. */
export function useMarkRunSeen(projectId: string, ritualId: string) {
  const invalidate = useInvalidate(projectId);
  return useMutation({
    mutationFn: (runId: string) => markRitualRunSeen(projectId, ritualId, runId),
    onSuccess: (_, runId) => invalidate(ritualId, runId),
  });
}

export function useReplyToRun(projectId: string, ritualId: string, runId: string) {
  const invalidate = useInvalidate(projectId);
  return useMutation({
    mutationFn: (text: string) => replyToRitualRun(projectId, ritualId, runId, text),
    onSuccess: () => invalidate(ritualId, runId),
    onError: () => invalidate(ritualId, runId),
  });
}

export function useStopRun(projectId: string, ritualId: string, runId: string) {
  const invalidate = useInvalidate(projectId);
  return useMutation({
    mutationFn: () => stopRitualRun(projectId, ritualId, runId),
    onSuccess: () => invalidate(ritualId, runId),
    onError: () => invalidate(ritualId, runId),
  });
}
