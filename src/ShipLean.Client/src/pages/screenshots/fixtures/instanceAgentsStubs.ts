import type {
  AgentConnectionDto,
  AgentConnectionIssuedDto,
  AgentConnectionPut,
} from '../../../features/settings/instance/agents/model';
import {
  agentRunsPage,
  failedDemoRun,
} from '../../../features/settings/instance/agents/runs/ct/runsFixtures';
import type { Page } from '../shoot';

// The Instance settings › Agents tab for the Cursor connection shots (design/screens/cursor-agents-*.png): a relay and a
// Cursor connection on a pool, the way mock-up A1 lists them.
export const relayConnection: AgentConnectionDto = {
  id: 'c-1',
  type: 'linear-compatible',
  name: 'Home relay',
  receiverUrl: 'https://relay.example.com/hook',
  signingSecretLast4: 'a1b2',
  callbackTokenLast4: 'c3d4',
  createdAt: '2026-10-28T09:00:00Z',
  updatedAt: '2026-10-28T09:00:00Z',
  archivedAt: null,
};

export const cursorConnection: AgentConnectionDto = {
  ...relayConnection,
  id: 'c-2',
  type: 'cursor-cloud',
  name: 'Cursor · eu-build pool',
  receiverUrl: 'https://api.cursor.com',
  cursor: {
    apiOrigin: 'https://api.cursor.com',
    auth: 'serviceAccount',
    pool: 'eu-build',
    defaultModel: 'claude-4.6-sonnet',
    agentOrigin: null,
    autoCreatePr: true,
    demoCapable: false,
    maxLiveSessionsPerProject: 5,
  },
  apiKeyLast4: '7f3a',
};

const health = (label: string) => ({
  lastDeliveredAt: '2026-12-20T10:00:00Z',
  lastDeliveredLabel: label,
  failedLast24h: 0,
  lastFailedAt: null,
  lastFailedLabel: null,
  lastError: null,
});

export interface AgentsStubOptions {
  /** Create answers a validation error blaming apiKey with this text (mock-up A3). */
  refuseKey?: string;
  /** Test connection answers this (mock-up A5). */
  testAnswer?: { reached: boolean; httpStatus: number | null; error: string | null };
}

export async function stubInstanceAgents(page: Page, options: AgentsStubOptions = {}) {
  const list = [relayConnection, cursorConnection];
  await page.route('**/api/instance/agent-runs**', (route) =>
    route.fulfill({
      json: new URL(route.request().url()).pathname.endsWith('/agent-runs')
        ? agentRunsPage
        : failedDemoRun,
    }),
  );
  await page.route('**/api/instance/agent-connections**', async (route) => {
    const request = route.request();
    const path = new URL(request.url()).pathname.replace('/api/instance/agent-connections', '');
    if (request.method() === 'GET' && path === '') return route.fulfill({ json: list });
    if (path === '/c-1/health') return route.fulfill({ json: health('5 minutes ago') });
    if (path.endsWith('/health')) return route.fulfill({ json: health('12 minutes ago') });
    if (path.endsWith('/cursor-models'))
      return route.fulfill({
        json: [
          { id: 'claude-4.6-sonnet', name: 'Sonnet' },
          { id: 'composer-2', name: 'Composer' },
        ],
      });
    if (path.endsWith('/test'))
      return route.fulfill({ json: { ...options.testAnswer, durationMs: 120 } });
    const body = request.postDataJSON() as AgentConnectionPut;
    if (options.refuseKey)
      return route.fulfill({
        status: 400,
        json: { code: 'validation', field: 'apiKey', error: options.refuseKey },
      });
    const issued: AgentConnectionIssuedDto = {
      connection: { ...cursorConnection, name: body.name },
      signingSecret: null,
      callbackToken: null,
    };
    return route.fulfill({ json: issued });
  });
}
