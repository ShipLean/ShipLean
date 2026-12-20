import { Fragment, type ReactNode, useEffect, useMemo, useRef } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import type { RitualDto, RitualRunDto, RitualRunState } from '@shiplean/core/api/rituals';
import { RunStateChip } from '../parts/RunStateChip';
import { RitualRunPanel } from '../run/RitualRunPanel';
import { useMarkRunSeen, useRitualRun, useRitualRuns } from '../ritualQueries';
import { ritualsTestIds as ids } from '../testIds';

// The card "Runs" of one ritual (design/screens/ritual.light.png, ritual-phone.light.png): a table of its runs, newest first, 20
// at a time, with the open run under its own row. At the touch breakpoint each run is a card: the table is the same markup with
// its rows laid out as a grid (the mock-up's `table.rr`). The page owns which run is open (`runId`, in its address).
export function RitualRuns({
  project,
  ritual,
  runId,
  onRunChange,
}: {
  project: ProjectDto;
  ritual: RitualDto;
  runId: string | undefined;
  onRunChange: (runId: string | undefined) => void;
}) {
  const runs = useRitualRuns(project.id, ritual.id);
  const linked = useRitualRun(project.id, ritual.id, runId);
  const markSeen = useMarkRunSeen(project.id, ritual.id);

  // A page that is read again can overlap the next one: a run is listed once.
  const rows = useMemo(() => {
    const seen = new Set<string>();
    return (runs.data?.pages ?? [])
      .flatMap((page) => page.runs)
      .filter((run) => (seen.has(run.id) ? false : Boolean(seen.add(run.id))));
  }, [runs.data]);

  // A linked run older than the pages loaded so far is its own row after them. It is the run the panel reads, so no request is
  // added. Once "Show older runs" loads its page it is in `rows`, and this row goes.
  const inRows = runId !== undefined && rows.some((run) => run.id === runId);
  const extra = !inRows && runId !== undefined ? linked.data?.run : undefined;
  const shown = extra === undefined ? rows : [...rows, extra];
  // The run's state as far as the page knows. The row and the run's own read can differ for a moment: a run that either says has
  // ended has ended, because a run never goes live again.
  const states = [rows.find((run) => run.id === runId)?.state, linked.data?.run.state];
  const known = states.some((state) => state !== undefined);
  const ended = states.some((state) => state !== undefined && !liveStates.has(state));

  // Opening a run as an admin marks it and every older one as seen, but the server skips a run that is still live. So the mark
  // goes once when the run is opened and, when it was live then, once more after it has ended while it is open. A run is marked
  // at most once for each of the two, however often this runs again (strict mode, the runs read again), and a failed request is
  // not tried again. A run that doesn't exist is not marked.
  const marked = useRef(new Map<string, 'live' | 'ended'>());
  const { mutate } = markSeen;
  useEffect(() => {
    if (!ritual.canManage || runId === undefined || !known) return;
    const last = marked.current.get(runId);
    if (last === 'ended' || (last === 'live' && !ended)) return;
    marked.current.set(runId, ended ? 'ended' : 'live');
    mutate(runId);
  }, [ritual.canManage, runId, known, ended, mutate]);

  const countText =
    ritual.firstRunLabel === null
      ? null
      : `${ritual.runCount} ${ritual.runCount === 1 ? 'run' : 'runs'} since ${ritual.firstRunLabel}`;
  const panel =
    runId === undefined ? null : (
      <RitualRunPanel
        project={project}
        ritualId={ritual.id}
        runId={runId}
        canManage={ritual.canManage}
      />
    );

  let body;
  if (runs.isPending) {
    body = (
      <p
        data-testid={ids.runsLoading}
        className="m-0 px-[14px] py-3 text-[length:var(--text-sm)] text-ink-muted"
      >
        Loading runs…
      </p>
    );
  } else if (runs.data === undefined) {
    body = (
      <div
        data-testid={ids.runsError}
        role="alert"
        className="grid justify-items-start gap-2 px-[14px] py-3 text-[length:var(--text-md)]"
      >
        <p className="m-0">The runs could not be loaded.</p>
        <button
          type="button"
          data-testid={ids.runsRetry}
          className="btn"
          onClick={() => void runs.refetch()}
        >
          Try again
        </button>
      </div>
    );
  } else {
    body = (
      <>
        {shown.length === 0 && panel === null ? (
          <p
            data-testid={ids.runsEmpty}
            className="m-0 px-[14px] py-3 text-[length:var(--text-sm)] text-ink-muted"
          >
            No runs yet.
          </p>
        ) : (
          <table className="w-full table-fixed border-collapse touch:block touch:[&_tbody]:block">
            <thead className="touch:hidden">
              <tr>
                {['Due', 'State', 'What happened', 'Started by', 'Took'].map((heading, index) => (
                  <th
                    key={heading}
                    scope="col"
                    className={`h-[30px] border-b border-edge px-[10px] text-left text-[length:var(--text-xs)] font-medium whitespace-nowrap text-ink-muted first:pl-[14px] ${columnWidths[index]}`}
                  >
                    {heading}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {shown.map((run) => (
                <Row
                  key={run.id}
                  run={run}
                  open={run.id === runId}
                  panel={panel}
                  onToggle={() => onRunChange(run.id === runId ? undefined : run.id)}
                />
              ))}
              {runId !== undefined && !shown.some((run) => run.id === runId) ? (
                <tr>
                  <td colSpan={5} className="p-[10px] touch:block touch:px-[10px] touch:pt-0">
                    {panel}
                  </td>
                </tr>
              ) : null}
            </tbody>
          </table>
        )}
        {runs.hasNextPage ? (
          <div className="flex flex-wrap items-center gap-x-3 gap-y-1 border-t border-edge p-2">
            <button
              type="button"
              data-testid={ids.runsMore}
              className="btn"
              disabled={runs.isFetchingNextPage}
              onClick={() => void runs.fetchNextPage()}
            >
              Show older runs
            </button>
            {runs.isFetchNextPageError ? (
              <span
                data-testid={ids.runsError}
                role="alert"
                className="text-[length:var(--text-sm)] text-ink"
              >
                The older runs could not be loaded.
              </span>
            ) : null}
          </div>
        ) : null}
      </>
    );
  }

  return (
    <section
      data-testid={ids.runs}
      className="min-w-0 overflow-hidden rounded-[8px] border border-edge bg-panel"
    >
      <header
        data-testid={ids.runsHead}
        className="flex min-h-9 items-center gap-2 border-b border-edge px-[14px] py-1"
      >
        <h2 className="m-0 text-[length:var(--text-md)] font-semibold text-ink">Runs</h2>
        {countText === null ? null : (
          <span
            data-testid={ids.runsCount}
            className="text-[length:var(--text-sm)] text-ink-muted touch:hidden"
          >
            {countText}
          </span>
        )}
      </header>
      {body}
    </section>
  );
}

const liveStates: ReadonlySet<RitualRunState> = new Set(['starting', 'working', 'needsInput']);

// The last column is wider than the design's: the server's labels run from "under 1 min" to "23 h 59 min", and the design only
// drew "14 min", so 58 px cut them.
const columnWidths = ['w-[142px]', 'w-[92px]', '', 'w-[120px]', 'w-[104px]'];

function Row({
  run,
  open,
  panel,
  onToggle,
}: {
  run: RitualRunDto;
  open: boolean;
  panel: ReactNode;
  onToggle: () => void;
}) {
  return (
    <Fragment>
      <tr
        data-testid={ids.runRow}
        aria-expanded={open}
        onClick={onToggle}
        className={`cursor-pointer border-b border-edge/60 hover:bg-signal-soft/55 touch:grid touch:grid-cols-[minmax(0,1fr)_auto] touch:gap-x-[10px] touch:gap-y-[3px] touch:border-edge touch:px-3 touch:py-[10px] ${open ? 'border-b-0 bg-signal-soft/45 touch:border-b' : ''}`}
      >
        <td className="h-10 py-[5px] pr-[10px] pl-[14px] align-middle whitespace-nowrap touch:col-start-1 touch:row-start-1 touch:h-auto touch:p-0">
          <button
            type="button"
            data-testid={ids.runDue}
            aria-expanded={open}
            className={`${open ? 'btn !h-6 !px-[7px]' : 'inline-flex h-6 items-center rounded-control border border-transparent px-[7px] text-[length:var(--text-sm)] text-ink hover:border-edge focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-signal'} touch:min-h-(--touch-target)`}
          >
            {run.dueLabel}
          </button>
        </td>
        <td className="px-[10px] py-[5px] align-middle touch:col-start-2 touch:row-start-1 touch:self-center touch:p-0">
          <RunStateChip state={run.state} />
        </td>
        <td
          data-testid={ids.runText}
          className="px-[10px] py-[5px] align-middle text-[length:var(--text-sm)] break-words text-ink touch:col-span-2 touch:p-0 touch:leading-[var(--leading)]"
        >
          <div className="line-clamp-2">{run.text}</div>
        </td>
        <td
          data-testid={ids.runStartedBy}
          className="px-[10px] py-[5px] align-middle text-[length:var(--text-sm)] text-ink-muted touch:col-start-1 touch:p-0 touch:text-[length:var(--text-xs)] touch:leading-[var(--leading)]"
        >
          {run.startedByLabel}
        </td>
        <td
          data-testid={ids.runTook}
          className="px-[10px] py-[5px] align-middle text-[length:var(--text-sm)] whitespace-nowrap text-ink-muted touch:col-start-2 touch:p-0 touch:text-right touch:text-[length:var(--text-xs)] touch:leading-[var(--leading)]"
        >
          {run.tookLabel ?? '–'}
        </td>
      </tr>
      {open ? (
        <tr className="touch:block [&:last-child>td]:border-b-0">
          {/* The tint of the selected row runs on around the card (the design's `.open > td`). */}
          <td
            data-testid={ids.runArea}
            colSpan={5}
            className="border-b border-edge/60 bg-signal-soft/45 px-[14px] pt-0 pb-[14px] touch:block touch:px-[10px] touch:pb-[10px]"
          >
            {panel}
          </td>
        </tr>
      ) : null}
    </Fragment>
  );
}
