import type { AgentSessionDto, AgentSessionState } from '@shiplean/core/api/agentSessions';
import { Chip, type ChipTone } from '../../components/Chip';
import { StateLockIcon } from '../../components/stateLock/StateLockIcon';
import { agentPanelTestIds as ids } from './testIds';

const stateChip: Record<AgentSessionState, { tone: ChipTone; label: string }> = {
  submitted: { tone: 'muted', label: 'Starting' },
  working: { tone: 'accent', label: 'Working' },
  inputRequired: { tone: 'warn', label: 'Needs input' },
  completed: { tone: 'ok', label: 'Completed' },
  failed: { tone: 'danger', label: 'Failed' },
  canceled: { tone: 'muted', label: 'Canceled' },
  stale: { tone: 'warn', label: 'Stale' },
};

// Who ran the session, how it stands, and when it started and last did something (labels come from the server).
export function SessionHeader({
  session,
  move,
}: {
  session: AgentSessionDto;
  /** The move that started the session, such as "New → Active"; known only while its automation holds the state. */
  move?: string;
}) {
  const chip = stateChip[session.state];
  return (
    <div className="flex flex-wrap items-center gap-x-2 gap-y-1 text-[length:var(--text-sm)]">
      <b data-testid={ids.connection} className="font-semibold">
        {session.connectionName}
      </b>
      <span data-testid={ids.state} data-state={session.state}>
        <Chip tone={chip.tone}>{chip.label}</Chip>
      </span>
      {session.stateLocked ? (
        <span data-testid={ids.stateLocked}>
          <Chip>
            <StateLockIcon />
            State locked
          </Chip>
        </span>
      ) : null}
      <span data-testid={ids.started} className="text-[length:var(--text-xs)] text-ink-muted">
        Started {session.startedLabel}
        {move ? ` by ${move}` : null}
      </span>
      <span data-testid={ids.lastActivity} className="text-[length:var(--text-xs)] text-ink-muted">
        {session.endedLabel
          ? `Ended ${session.endedLabel}`
          : `Last activity ${session.lastActivityLabel}`}
      </span>
    </div>
  );
}

// What the session's automation did with the item. The text can quote the agent, so it is text and nothing else.
export function SessionResult({
  session,
  className = '',
}: {
  session: AgentSessionDto;
  className?: string;
}) {
  const result = session.automationResult;
  if (!result) return null;
  return (
    <div
      data-testid={ids.result}
      data-ok={result.ok}
      className={`rounded-control border-l-[3px] bg-canvas px-2.5 py-[7px] text-[length:var(--text-sm)] wrap-anywhere ${result.ok ? 'border-l-good' : 'border-l-caution'} ${className}`}
    >
      {result.text}
    </div>
  );
}
