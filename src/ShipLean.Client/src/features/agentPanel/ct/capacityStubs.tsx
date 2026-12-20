import type { AgentPanelDto } from '@shiplean/core/api/agentSessions';
import type { MountResult } from '@playwright/experimental-ct-react';
import { mei, story } from '../../workItem/ct/fixtures';
import { stubApi } from '../../workItem/ct/stubApi';
import { stubComments } from '../../workItem/ct/stubDetails';
import { WorkItemDetailsHarness } from '../../workItem/ct/WorkItemDetailsHarness';
import { capacityEnd } from './capacityFixtures';

export const route = { hooksConfig: { route: '/p/SHIP/items/SHIP-141' } };

export type PageArg = Parameters<typeof stubComments>[0];

// Reads the panel and answers Start: a new submitted session, or the given refusal.
export async function stubPanel(page: PageArg, initial: AgentPanelDto, refuse?: string) {
  let panel = initial;
  const starts: string[] = [];
  await page.route('**/api/work-items/*/agent-sessions', (r) =>
    r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(panel) }),
  );
  await page.route('**/api/work-items/*/agent-session', (r) => {
    starts.push(r.request().method());
    if (refuse) {
      return r.fulfill({
        status: 409,
        contentType: 'application/json',
        body: JSON.stringify({ error: refuse, code: 'conflict' }),
      });
    }
    panel = {
      visible: true,
      availability: { canStart: false, reason: 'liveSession', message: 'Running.', warning: null },
      sessions: [
        {
          ...capacityEnd,
          id: 's-new',
          state: 'submitted',
          live: true,
          endedLabel: null,
          endReason: null,
          endText: null,
          endDetail: null,
        },
        ...panel.sessions,
      ],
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
