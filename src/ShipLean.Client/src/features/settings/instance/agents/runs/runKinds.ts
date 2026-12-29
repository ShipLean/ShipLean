import type { AgentRunMode } from '@shiplean/core/api/agentRuns';

/** What each mode is called on screen. */
export const runKinds: Record<AgentRunMode, string> = {
  implement: 'Work item',
  propose: 'Issue proposal',
  demo: 'Demo',
  design: 'Design',
  ritual: 'Ritual',
};
