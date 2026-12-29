import { Link } from 'react-router-dom';
import { ApiRequestError } from '@shiplean/core/api/client';
import type { AgentRunDto } from '@shiplean/core/api/agentRuns';
import { SessionBody } from '../../../../agentPanel/SessionBody';
import { SessionHeader } from '../../../../agentPanel/SessionHeader';
import { routePath } from '../../../../../routes';
import { settingsTestIds as ids } from '../../../testIds';
import { useAgentRun } from './runsQuery';

// Where the run's subject lives: the ritual's page with this run open, or the work item.
function subjectPath({ projectKey: key, subject }: AgentRunDto): string | null {
  if (subject === null) return null;
  if (subject.ritualId !== null)
    return routePath(
      'ritual',
      { key, ritualId: subject.ritualId },
      { run: subject.ritualRunId ?? undefined },
    );
  return subject.itemKey === null ? null : routePath('workItem', { key, itemKey: subject.itemKey });
}

/** The open run, as the Agent panel draws a session. `run` is its row, undefined for a linked run the list hasn't loaded. */
export function RunDetail({ id, run }: { id: string; run: AgentRunDto | undefined }) {
  const query = useAgentRun(id);
  const session = query.data;
  const path = run === undefined ? null : subjectPath(run);
  if (session === undefined) {
    return query.isError ? (
      <p
        role="alert"
        data-testid={ids.agentRunsDetailError}
        className="m-0 text-[length:var(--text-sm)] text-alert"
      >
        {query.error instanceof ApiRequestError ? query.error.message : "Couldn't load this run."}
      </p>
    ) : (
      <p className="m-0 text-[length:var(--text-sm)] text-ink-muted">Loading run…</p>
    );
  }
  return (
    <section
      data-testid={ids.agentRunsDetail}
      data-run-id={id}
      aria-label="Run"
      className="grid min-w-0 gap-[10px] rounded-[8px] border border-edge bg-panel px-[14px] py-3 text-[length:var(--text-sm)] [overflow-wrap:anywhere]"
    >
      <SessionHeader session={session} />
      <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-[length:var(--text-xs)] text-ink-muted">
        {path === null ? null : (
          <Link data-testid={ids.agentRunsSubjectLink} to={path} className="text-signal underline">
            {run?.subject?.itemKey ? `Open ${run.subject.itemKey}` : 'Open the ritual'}
          </Link>
        )}
        <span>
          Run id <span className="font-mono">{id}</span>
        </span>
      </div>
      <SessionBody session={session} replyHint={false} />
    </section>
  );
}
