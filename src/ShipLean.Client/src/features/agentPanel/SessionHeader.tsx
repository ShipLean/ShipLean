import type { AgentSessionDto } from '@shiplean/core/api/agentSessions';
import { Chip } from '../../components/Chip';
import { sessionStateChips } from './sessionStateChips';
import { agentPanelTestIds as ids } from './testIds';

// Who ran the session, how it stands, and when it started and last did something (labels come from the server).
export function SessionHeader({ session }: { session: AgentSessionDto }) {
  const chip = sessionStateChips[session.state];
  return (
    <div className="flex flex-wrap items-center gap-x-2 gap-y-1 text-[length:var(--text-sm)]">
      <b data-testid={ids.connection} className="font-semibold">
        {session.connectionName}
      </b>
      <span data-testid={ids.state} data-state={session.state}>
        <Chip tone={chip.tone}>{chip.label}</Chip>
      </span>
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
