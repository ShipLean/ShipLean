import { Fragment } from 'react';
import type { AgentRunDto } from '@shiplean/core/api/agentRuns';
import { Chip } from '../../../../../components/Chip';
import { sessionStateChips } from '../../../../agentPanel/sessionStateChips';
import { settingsTestIds as ids } from '../../../testIds';
import { RunDetail } from './RunDetail';
import { runKinds } from './runKinds';

const cell = 'px-[10px] py-[6px] align-top text-[length:var(--text-sm)] touch:p-0';

/** One run, with its log under it while open. A run of a project the admin isn't in has no subject and doesn't open. */
export function RunRow({
  run,
  open,
  onToggle,
}: {
  run: AgentRunDto;
  open: boolean;
  onToggle: () => void;
}) {
  const { subject } = run;
  const chip = sessionStateChips[run.state];
  return (
    <Fragment>
      <tr
        data-testid={ids.agentRunsRow}
        data-run-id={run.id}
        onClick={subject === null ? undefined : onToggle}
        className={`border-b border-edge/60 touch:grid touch:grid-cols-[minmax(0,1fr)_auto] touch:gap-x-[10px] touch:gap-y-[3px] touch:px-3 touch:py-[10px] ${subject === null ? '' : 'cursor-pointer hover:bg-signal-soft/55'} ${open ? 'bg-signal-soft/45' : ''}`}
      >
        <td className={`${cell} pl-[14px] whitespace-nowrap`}>
          {subject === null ? (
            <span className="text-ink-muted">{run.startedLabel}</span>
          ) : (
            <button
              type="button"
              data-testid={ids.agentRunsOpen}
              aria-expanded={open}
              className="rounded-control text-ink underline decoration-edge underline-offset-4 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-signal touch:min-h-(--touch-target)"
            >
              {run.startedLabel}
            </button>
          )}
        </td>
        <td
          data-testid={ids.agentRunsRowState}
          data-state={run.state}
          className={`${cell} touch:self-center`}
        >
          <Chip tone={chip.tone}>{chip.label}</Chip>
        </td>
        <td
          data-testid={ids.agentRunsRowKind}
          className={`${cell} text-ink-muted touch:col-span-2`}
        >
          {runKinds[run.mode]}
        </td>
        <td className={`${cell} min-w-0 break-words touch:col-span-2`}>
          <div data-testid={ids.agentRunsSubject} className="line-clamp-2 text-ink">
            <span className="mr-2 font-mono text-[length:var(--text-xs)] text-ink-muted">
              {subject?.itemKey ?? run.projectKey}
            </span>
            {subject === null ? (
              <span className="text-ink-muted">
                You aren&apos;t a member of {run.projectKey}. Join it on the Projects tab to open
                this run.
              </span>
            ) : (
              subject.title
            )}
            {subject?.designName ? (
              <span className="text-ink-muted"> · {subject.designName}</span>
            ) : null}
          </div>
          {run.text === null ? null : (
            <div
              data-testid={ids.agentRunsText}
              className="line-clamp-2 text-[length:var(--text-xs)] text-ink-muted"
            >
              {run.text}
            </div>
          )}
        </td>
        <td data-testid={ids.agentRunsBy} className={`${cell} min-w-0 break-words text-ink-muted`}>
          {run.startedByName}
          <div className="text-[length:var(--text-xs)]">{run.connectionName}</div>
        </td>
        <td
          data-testid={ids.agentRunsTook}
          className={`${cell} whitespace-nowrap text-ink-muted touch:text-right`}
        >
          {run.tookLabel ?? '–'}
        </td>
      </tr>
      {open ? (
        <tr className="touch:block">
          <td
            colSpan={6}
            className="border-b border-edge/60 bg-signal-soft/45 px-[14px] pb-[14px] touch:block touch:px-[10px] touch:pb-[10px]"
          >
            <RunDetail id={run.id} run={run} />
          </td>
        </tr>
      ) : null}
    </Fragment>
  );
}
