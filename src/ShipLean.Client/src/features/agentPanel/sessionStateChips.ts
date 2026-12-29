import type { AgentSessionState } from '@shiplean/core/api/agentSessions';
import type { ChipTone } from '../../components/Chip';

/** How each session state reads, on the Agent panel and in the runs list. */
export const sessionStateChips: Record<AgentSessionState, { tone: ChipTone; label: string }> = {
  submitted: { tone: 'muted', label: 'Starting' },
  working: { tone: 'accent', label: 'Working' },
  inputRequired: { tone: 'warn', label: 'Needs input' },
  completed: { tone: 'ok', label: 'Completed' },
  failed: { tone: 'danger', label: 'Failed' },
  canceled: { tone: 'muted', label: 'Canceled' },
  stale: { tone: 'warn', label: 'Stale' },
};
