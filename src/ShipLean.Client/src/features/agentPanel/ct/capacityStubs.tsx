import type { AgentPanelDto } from '@shiplean/core/api/agentSessions';
import type { MountResult } from '@playwright/experimental-ct-react';
import { mei, story } from '../../workItem/ct/fixtures';
import { stubApi } from '../../workItem/ct/stubApi';
import { stubComments } from '../../workItem/ct/stubDetails';
import { WorkItemDetailsHarness } from '../../workItem/ct/WorkItemDetailsHarness';
import { capacityEnd } from './capacityFixtures';

export const route = { hooksConfig: { route: '/p/SHIP/items/SHIP-141' } };

export type PageArg = Parameters<typeof stubComments>[0];

export const liveSessionMessage = 'An agent session is already running on this item.';

export type Refusal = { status: number; code: string; error: string };

// What Start does next: refuse the way the server does (400 validation or 409 conflict), answer 200 submitted, or answer
// 200 submitted and let the first delivery end the new session `capacity` (how a full Cursor pool really arrives).
export type StartOutcome = 'submitted' | 'endsCapacity' | Refusal;

// Reads the panel and answers Start.
export async function stubPanel(
  page: PageArg,
  initial: AgentPanelDto,
  outcome: StartOutcome = 'submitted',
) {
  let panel = initial;
  const starts: string[] = [];
  await page.route('**/api/work-items/*/agent-sessions', (r) =>
    r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(panel) }),
  );
  await page.route('**/api/work-items/*/agent-session', (r) => {
    starts.push(r.request().method());
    if (typeof outcome === 'object') {
      return r.fulfill({
        status: outcome.status,
        contentType: 'application/json',
        body: JSON.stringify({ error: outcome.error, code: outcome.code }),
      });
    }
    const again = outcome === 'endsCapacity';
    const fresh = {
      ...capacityEnd,
      id: 's-new',
      ...(again
        ? { startedLabel: 'just now', endedLabel: 'just now' }
        : {
            state: 'submitted' as const,
            live: true,
            endedLabel: null,
            endReason: null,
            endText: null,
            endDetail: null,
          }),
    };
    panel = {
      visible: true,
      availability: again
        ? panel.availability
        : { canStart: false, reason: 'liveSession', message: liveSessionMessage, warning: null },
      sessions: [fresh, ...panel.sessions],
    };
    return r.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ sessionId: 's-new', state: 'submitted' }),
    });
  });
  return { starts };
}

export async function mountPanel(
  mount: (node: React.JSX.Element, options: typeof route) => Promise<MountResult>,
  page: PageArg,
) {
  await stubApi(page, story);
  await stubComments(page, mei, []);
  return mount(<WorkItemDetailsHarness itemKey="SHIP-141" />, route);
}
