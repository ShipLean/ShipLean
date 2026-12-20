import type { AgentPanelDto, AgentStartAvailabilityDto } from '@shiplean/core/api/agentSessions';
import { canStart, endedSession } from './fixtures';

// A Cursor pool with no free workers (mock-up B1). Values are the mock-up's samples; the sentence follows AgentEndText.
export const poolName = 'Cursor · eu-build pool';

export const capacityEnd = endedSession('s-capacity', {
  connectionName: poolName,
  state: 'failed',
  startedLabel: '3 minutes ago',
  endedLabel: '3 minutes ago',
  endReason: 'capacity',
  endText: 'The agent platform had no room: pool eu-build has no free workers (8 of 8 busy).',
  endDetail: 'pool eu-build has no free workers (8 of 8 busy).',
});

export const capacityPanel: AgentPanelDto = {
  visible: true,
  availability: canStart,
  sessions: [capacityEnd],
};

// C3's fixed message for the start block.
export const atCapacity: AgentStartAvailabilityDto = {
  canStart: false,
  reason: 'atCapacity',
  message:
    'This agent connection is at its limit of running sessions for the project. Try again when one has finished.',
  warning: null,
};

export const atCapacityPanel: AgentPanelDto = {
  visible: true,
  availability: atCapacity,
  sessions: [],
};
