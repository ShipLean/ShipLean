import unreachable from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/sprint-demo-ready-analytics-unreachable.json' with { type: 'json' };
import type { SprintDemoActionsDto, SprintDemoDto } from '@shiplean/core/api/demos';

export const createWarning = 'The last delivery to this connection failed 10 minutes ago.';

/** Create demo is on, and the connection's newest delivery failed. */
export const actionsWithWarning: SprintDemoActionsDto = {
  canCreate: true,
  createBlockedMessage: null,
  createWarning,
  canRetryYouTube: false,
};

/** A Ready demo whose analytics could not be read, with the server's warning. */
export const analyticsUnreadableDemo = unreachable as unknown as SprintDemoDto;
