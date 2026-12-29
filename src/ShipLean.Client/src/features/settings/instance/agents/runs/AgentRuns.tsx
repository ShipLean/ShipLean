import { useMemo } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { settingsTestIds as ids } from '../../../testIds';
import { errorText, isForbidden } from '../../model';
import { RunDetail } from './RunDetail';
import { RunRow } from './RunRow';
import { RunsFilters } from './RunsFilters';
import { AGENT_RUNS_ID, agentRunsKeys, useAgentRuns, useRunsAddress } from './runsQuery';

const columns = [
  ['Started', 'w-[142px]'],
  ['State', 'w-[100px]'],
  ['Kind', 'w-[116px]'],
  ['Run', ''],
  ['Started by', 'w-[150px]'],
  ['Took', 'w-[104px]'],
] as const;

/** Every agent run on the install, newest first: searched and filtered on the server, a page at a time, each opening in place. */
export function AgentRuns() {
  const runsAddress = useRunsAddress();
  const { address, change, filtered } = runsAddress;
  const runs = useAgentRuns(address);
  const queryClient = useQueryClient();
  // Pages read at different moments can overlap: a run is listed once.
  const rows = useMemo(
    () => [
      ...new Map(
        (runs.data?.pages ?? []).flatMap((page) => page.runs).map((run) => [run.id, run]),
      ).values(),
    ],
    [runs.data],
  );
  // The connections above already say that this tab is for instance admins.
  if (isForbidden(runs.error)) return null;

  const total = runs.data?.pages.at(-1)?.total;
  const linked =
    address.run !== undefined && !rows.some((run) => run.id === address.run) ? address.run : null;
  const refresh = () => {
    void runs.refetch();
    if (address.run !== undefined)
      void queryClient.invalidateQueries({ queryKey: agentRunsKeys.one(address.run) });
  };

  return (
    <div className="px-4 pb-4">
      <section
        id={AGENT_RUNS_ID}
        data-testid={ids.agentRuns}
        aria-label="Runs"
        className="min-w-0 rounded-panel border border-edge bg-panel"
      >
        <header className="flex items-center gap-2 border-b border-edge px-4 py-2">
          <h2 className="m-0 text-[length:var(--text-md)] font-semibold text-ink">Runs</h2>
          {total === undefined ? null : (
            <span
              data-testid={ids.agentRunsCount}
              className="text-[length:var(--text-sm)] text-ink-muted"
            >
              {`${total} ${total === 1 ? 'run' : 'runs'}`}
            </span>
          )}
          <button
            type="button"
            data-testid={ids.agentRunsRefresh}
            className="btn-ghost ml-auto"
            disabled={runs.isFetching}
            onClick={refresh}
          >
            Refresh
          </button>
        </header>
        <RunsFilters {...runsAddress} />
        {linked === null ? null : (
          <div className="border-b border-edge/60 bg-signal-soft/45 p-[14px]">
            <RunDetail key={linked} id={linked} run={undefined} />
          </div>
        )}
        {runs.isPending ? (
          <p className="m-0 px-4 py-3 text-[length:var(--text-sm)] text-ink-muted">Loading runs…</p>
        ) : null}
        {runs.isError ? (
          <p
            role="alert"
            data-testid={ids.agentRunsError}
            className="m-0 px-4 py-3 text-[length:var(--text-sm)] text-alert"
          >
            {errorText(runs.error)}
          </p>
        ) : null}
        {runs.data !== undefined && rows.length === 0 ? (
          <p
            data-testid={ids.agentRunsEmpty}
            className="m-0 px-4 py-3 text-[length:var(--text-sm)] text-ink-muted"
          >
            {filtered ? 'No runs match.' : 'No runs yet.'}
          </p>
        ) : null}
        {rows.length === 0 ? null : (
          <table className="w-full table-fixed border-collapse touch:block touch:[&_tbody]:block">
            <thead className="touch:hidden">
              <tr>
                {columns.map(([heading, width]) => (
                  <th
                    key={heading}
                    scope="col"
                    className={`h-[30px] border-b border-edge px-[10px] text-left text-[length:var(--text-xs)] font-medium whitespace-nowrap text-ink-muted first:pl-[14px] ${width}`}
                  >
                    {heading}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {rows.map((run) => (
                <RunRow
                  key={run.id}
                  run={run}
                  open={run.id === address.run}
                  onToggle={() => change({ run: run.id === address.run ? undefined : run.id })}
                />
              ))}
            </tbody>
          </table>
        )}
        {runs.hasNextPage ? (
          <div className="flex items-center gap-3 p-2">
            <button
              type="button"
              data-testid={ids.agentRunsMore}
              className="btn"
              disabled={runs.isFetchingNextPage}
              onClick={() => void runs.fetchNextPage()}
            >
              Show older runs
            </button>
            <span className="text-[length:var(--text-sm)] text-ink-muted">
              {`${rows.length} of ${total}`}
            </span>
          </div>
        ) : null}
      </section>
    </div>
  );
}
