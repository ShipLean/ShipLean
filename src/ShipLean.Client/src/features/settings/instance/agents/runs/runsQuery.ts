import { useCallback } from 'react';
import { useSearchParams } from 'react-router-dom';
import { keepPreviousData, useInfiniteQuery, useQuery } from '@tanstack/react-query';
import { getAgentRun, listAgentRuns, type AgentRunsFilter } from '@shiplean/core/api/agentRuns';

/** The Runs panel's element id: View runs on a connection scrolls to it. */
export const AGENT_RUNS_ID = 'agent-runs';

const FILTERS = ['words', 'connection', 'kind', 'state'] as const;
type RunsAddress = Partial<Record<(typeof FILTERS)[number] | 'run', string>>;

// The filters and the open run live in the address, so a run can be linked to and Back works.
export function useRunsAddress() {
  const [params, setParams] = useSearchParams();
  const read = (name: string) => params.get(name) || undefined;
  const address: RunsAddress = {
    words: read('words'),
    connection: read('connection'),
    kind: read('kind'),
    state: read('state'),
    run: read('run'),
  };
  const change = useCallback(
    (patch: RunsAddress) =>
      setParams(
        (current) => {
          const next = new URLSearchParams(current);
          for (const [name, value] of Object.entries(patch)) {
            if (value) next.set(name, value);
            else next.delete(name);
          }
          return next;
        },
        { replace: true },
      ),
    [setParams],
  );
  return { address, change, filtered: FILTERS.some((name) => address[name] !== undefined) };
}

const root = ['instance', 'agent-runs'] as const;
export const agentRunsKeys = {
  list: (filter: AgentRunsFilter) => [...root, 'list', filter] as const,
  one: (id: string) => [...root, 'one', id] as const,
};

/** The runs, newest first, 50 a page. No project is open here, so no event arrives: focus and Refresh read again. */
export function useAgentRuns({ words, connection, kind, state }: RunsAddress) {
  const filter: AgentRunsFilter = { words, connectionId: connection, mode: kind, state };
  return useInfiniteQuery({
    queryKey: agentRunsKeys.list(filter),
    queryFn: ({ pageParam }) => listAgentRuns(filter, pageParam),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (page) => page.nextBefore ?? undefined,
    placeholderData: keepPreviousData,
    refetchOnWindowFocus: true,
  });
}

/** The open run. Each read counts as opening it (instance.agent_run_opened), so only Refresh reads it again. */
export function useAgentRun(id: string) {
  return useQuery({
    queryKey: agentRunsKeys.one(id),
    queryFn: () => getAgentRun(id),
    refetchOnWindowFocus: false,
  });
}
