import type { AgentSessionDto, AgentSessionState } from '@shiplean/core/api/agentSessions';
import { Chip, type ChipTone } from '../../components/Chip';
import '../../components/stateLock/stateLock.css';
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

// The shared padlock's drawing: its component takes a whole lock, and a session carries only whether there is one.
function LockGlyph() {
  return (
    <svg
      className="state-lock-icon"
      width="11"
      height="12"
      viewBox="0 0 11 12"
      fill="none"
      aria-hidden="true"
    >
      <rect x="1" y="5" width="9" height="6.2" rx="1.4" fill="currentColor" />
      <path d="M3 5V3.4a2.5 2.5 0 0 1 5 0V5" stroke="currentColor" strokeWidth="1.5" />
    </svg>
  );
}

// Who ran the session, how it stands, and when it started and last did something (labels come from the server).
export function SessionHeader({ session }: { session: AgentSessionDto }) {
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
            <LockGlyph />
            State locked
          </Chip>
        </span>
      ) : null}
      <span data-testid={ids.started} className="text-[length:var(--text-xs)] text-ink-muted">
        Started {session.startedLabel}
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
export function SessionResult({ session }: { session: AgentSessionDto }) {
  const result = session.automationResult;
  if (!result) return null;
  return (
    <div
      data-testid={ids.result}
      data-ok={result.ok}
      className={`rounded-control border-l-[3px] bg-canvas px-2.5 py-[7px] text-[length:var(--text-sm)] wrap-anywhere ${result.ok ? 'border-l-good' : 'border-l-caution'}`}
    >
      {result.text}
    </div>
  );
}
