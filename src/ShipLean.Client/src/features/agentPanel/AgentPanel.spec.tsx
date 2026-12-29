import { expect, test } from '@playwright/experimental-ct-react';
import type {
  AgentActivityDto,
  AgentPanelDto,
  AgentSessionDto,
  AgentStartAvailabilityDto,
} from '@shiplean/core/api/agentSessions';
import { componentTestIds } from '../../components/testIds';
import { mei, stateLock, story } from '../workItem/ct/fixtures';
import { stubApi } from '../workItem/ct/stubApi';
import { stubComments } from '../workItem/ct/stubDetails';
import { WorkItemDetailsHarness } from '../workItem/ct/WorkItemDetailsHarness';
import { workItemTestIds } from '../workItem/testIds';
import { agentPanelTestIds as ids } from './testIds';

const route = { hooksConfig: { route: '/p/SHIP/items/SHIP-141' } };

const activity = (
  id: string,
  type: AgentActivityDto['type'],
  body: string | null,
  extra: Partial<AgentActivityDto> = {},
): AgentActivityDto => ({
  id,
  type,
  body,
  action: null,
  parameter: null,
  result: null,
  ephemeral: false,
  signal: null,
  createdAt: '2026-10-28T09:00:00+00:00',
  createdLabel: '5 minutes ago',
  ...extra,
});

const session = (id: string, extra: Partial<AgentSessionDto> = {}): AgentSessionDto => ({
  id,
  connectionName: 'Relay',
  connectionId: '00000010-0000-4000-8001-000000000001',
  state: 'working',
  live: true,
  stopRequested: false,
  startedAt: '2026-10-28T08:50:00+00:00',
  startedLabel: '15 minutes ago',
  lastActivityAt: '2026-10-28T09:00:00+00:00',
  lastActivityLabel: '5 minutes ago',
  endedLabel: null,
  urls: [],
  plan: [],
  activities: [],
  endReason: null,
  endText: null,
  endDetail: null,
  runLog: null,
  deliveries: [],
  usage: null,
  ...extra,
});

const cannotStart: AgentStartAvailabilityDto = {
  canStart: false,
  reason: 'liveSession',
  message: 'An agent session is already running on this item.',
  warning: null,
};
const canStart: AgentStartAvailabilityDto = {
  canStart: true,
  reason: null,
  message: '',
  warning: null,
};

// Stubs the panel's read, Start and Stop. A Stop marks the current session as stopping; a Start opens a new live session.
async function stubPanel(
  page: Parameters<typeof stubComments>[0],
  initial: AgentPanelDto,
  options: { failStop?: string } = {},
) {
  let panel = initial;
  const calls: string[] = [];
  await page.route('**/api/work-items/*/agent-sessions', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify(panel),
    }),
  );
  await page.route('**/api/work-items/*/agent-session/stop', (route) => {
    calls.push('stop');
    if (options.failStop) {
      return route.fulfill({
        status: 409,
        contentType: 'application/json',
        body: JSON.stringify({ error: options.failStop, code: 'conflict' }),
      });
    }
    const [current, ...rest] = panel.sessions;
    panel = { ...panel, sessions: [{ ...current, stopRequested: true }, ...rest] };
    return route.fulfill({ status: 204, contentType: 'application/json', body: '' });
  });
  await page.route('**/api/work-items/*/agent-session', (route) => {
    calls.push('start');
    panel = {
      ...panel,
      availability: cannotStart,
      sessions: [session('s-new', { state: 'submitted' }), ...panel.sessions],
    };
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ sessionId: 's-new', state: 'submitted' }),
    });
  });
  return { calls };
}

async function mountWith(
  mount: (
    node: React.JSX.Element,
    options: typeof route,
  ) => Promise<import('@playwright/experimental-ct-react').MountResult>,
  page: Parameters<typeof stubComments>[0],
) {
  await stubApi(page, story);
  await stubComments(page, mei, []);
  return mount(<WorkItemDetailsHarness itemKey="SHIP-141" />, route);
}

test('AgentPanel_WhenNoSessionAndNoConnection_ShouldStayOut', async ({ mount, page }) => {
  await stubPanel(page, {
    visible: false,
    availability: {
      canStart: false,
      reason: 'noConnection',
      message: 'No connection.',
      warning: null,
    },
    sessions: [],
  });
  const screen = await mountWith(mount, page);

  await expect(screen.getByTestId(workItemTestIds.commentsEmpty)).toBeVisible();
  await expect(screen.getByTestId(ids.panel)).toHaveCount(0);
});

test('AgentPanel_WhenASessionIsLive_ShouldShowHeaderLinksPlanAndActivities', async ({
  mount,
  page,
}) => {
  await stubPanel(page, {
    visible: true,
    availability: cannotStart,
    sessions: [
      session('s1', {
        urls: [{ label: 'Pull request', url: 'https://github.com/ShipLean/ShipLean/pull/9' }],
        plan: [
          { content: 'Write the test', status: 'completed' },
          { content: 'Fix it', status: 'inProgress' },
          { content: 'Ship it', status: 'pending' },
          { content: 'Old idea', status: 'canceled' },
        ],
        activities: [
          activity('a1', 'thought', 'Looking at the form'),
          activity('a2', 'action', null, { action: 'Edited', parameter: 'Form.tsx', result: 'ok' }),
          activity('a3', 'action', 'Running tests', { ephemeral: true }),
        ],
      }),
    ],
  });
  const screen = await mountWith(mount, page);

  await expect(screen.getByTestId(ids.connection)).toHaveText('Relay');
  await expect(screen.getByTestId(ids.state)).toContainText('Working');
  await expect(screen.getByTestId(ids.started)).toHaveText('Started 15 minutes ago');
  await expect(screen.getByTestId(ids.lastActivity)).toHaveText('Last activity 5 minutes ago');
  await expect(screen.getByTestId(ids.link)).toHaveAttribute(
    'href',
    'https://github.com/ShipLean/ShipLean/pull/9',
  );
  const steps = screen.getByTestId(ids.planStep);
  await expect(steps).toHaveCount(4);
  await expect(steps.nth(0)).toHaveAttribute('data-status', 'completed');
  await expect(steps.nth(1)).toHaveAttribute('data-status', 'inProgress');
  await expect(steps.nth(3)).toHaveAttribute('data-status', 'canceled');
  await expect(screen.getByTestId(ids.activity)).toHaveCount(2);
  await expect(screen.getByTestId(ids.activity).nth(1)).toContainText('Edited Form.tsx');
  await expect(screen.getByTestId(ids.activityEphemeral)).toContainText('Running tests');
  await expect(screen.getByTestId(ids.stop)).toBeVisible();
  await expect(screen.getByTestId(ids.start)).toHaveCount(0);
  await expect(screen.getByTestId(ids.startBlocked)).toHaveCount(0);
});

test('AgentPanel_WhenTheAgentAsks_ShouldHighlightTheQuestionAndSayToReplyInAComment', async ({
  mount,
  page,
}) => {
  await stubPanel(page, {
    visible: true,
    availability: cannotStart,
    sessions: [
      session('s1', {
        state: 'inputRequired',
        activities: [activity('a1', 'elicitation', 'Which branch should I use?')],
      }),
    ],
  });
  const screen = await mountWith(mount, page);

  await expect(screen.getByTestId(ids.state)).toContainText('Needs input');
  await expect(screen.getByTestId(ids.elicitation)).toContainText('Which branch should I use?');
  await expect(screen.getByTestId(ids.elicitationHint)).toContainText('Reply in a comment');
});

test('AgentPanel_WhenStopIsPressed_ShouldCallStopAndShowStopping', async ({ mount, page }) => {
  const stub = await stubPanel(page, {
    visible: true,
    availability: cannotStart,
    sessions: [session('s1')],
  });
  const screen = await mountWith(mount, page);

  await screen.getByTestId(ids.stop).click();

  await expect(screen.getByTestId(ids.stopping)).toBeVisible();
  await expect(screen.getByTestId(ids.stop)).toHaveCount(0);
  expect(stub.calls).toEqual(['stop']);
});

test('AgentPanel_WhenStopIsRefused_ShouldShowTheError', async ({ mount, page }) => {
  await stubPanel(
    page,
    { visible: true, availability: cannotStart, sessions: [session('s1')] },
    { failStop: 'No agent session is running on this item.' },
  );
  const screen = await mountWith(mount, page);

  await screen.getByTestId(ids.stop).click();

  await expect(screen.getByTestId(ids.actionError)).toHaveText(
    'No agent session is running on this item.',
  );
});

test('AgentPanel_WhenNoSessionIsLiveAndStartWorks_ShouldOfferStartAgent', async ({
  mount,
  page,
}) => {
  const stub = await stubPanel(page, {
    visible: true,
    availability: canStart,
    sessions: [session('s0', { state: 'completed', live: false, endedLabel: '1 hour ago' })],
  });
  const screen = await mountWith(mount, page);

  await expect(screen.getByTestId(ids.stop)).toHaveCount(0);
  await screen.getByTestId(ids.start).click();

  await expect(screen.getByTestId(ids.stop)).toBeVisible();
  await expect(screen.getByTestId(ids.start)).toHaveCount(0);
  expect(stub.calls).toEqual(['start']);
});

test('AgentPanel_WhenStartIsBlocked_ShouldSayWhatIsMissing', async ({ mount, page }) => {
  await stubPanel(page, {
    visible: true,
    availability: {
      canStart: false,
      reason: 'noRepository',
      message: "This project has no repository. Add its URL in the project's General settings.",
      warning: null,
    },
    sessions: [],
  });
  const screen = await mountWith(mount, page);

  await expect(screen.getByTestId(ids.startBlocked)).toContainText('no repository');
  await expect(screen.getByTestId(ids.start)).toHaveCount(0);
  await expect(screen.getByTestId(ids.stop)).toHaveCount(0);
});

test('AgentPanel_WhenEarlierSessionsExist_ShouldFoldThemUntilExpanded', async ({ mount, page }) => {
  await stubPanel(page, {
    visible: true,
    availability: canStart,
    sessions: [
      session('s2', {
        state: 'failed',
        live: false,
        endedLabel: '1 hour ago',
        activities: [activity('b1', 'thought', 'Newest session thought')],
      }),
      session('s1', {
        state: 'completed',
        live: false,
        endedLabel: '2 days ago',
        activities: [activity('a1', 'thought', 'Old session thought')],
      }),
    ],
  });
  const screen = await mountWith(mount, page);

  await expect(screen.getByTestId(ids.state)).toHaveCount(2);
  await expect(screen.getByText('Newest session thought')).toBeVisible();
  await expect(screen.getByText('Old session thought')).toBeHidden();
  await screen.getByTestId(ids.earlierSession).locator('summary').click();
  await expect(screen.getByText('Old session thought')).toBeVisible();
  await expect(screen.getByTestId(ids.lastActivity).nth(1)).toHaveText('Ended 2 days ago');
});

const ended = (id: string, extra: Partial<AgentSessionDto> = {}) =>
  session(id, { state: 'completed', live: false, endedLabel: '1 hour ago', ...extra });

test('AgentPanel_WhenTheSessionHoldsTheState_ShouldSayStateLocked', async ({ mount, page }) => {
  await stubPanel(page, {
    visible: true,
    availability: cannotStart,
    sessions: [session('s1', { stateLocked: true })],
  });
  const screen = await mountWith(mount, page);

  await expect(screen.getByTestId(ids.stateLocked)).toHaveText('State locked');
  await expect(
    screen.getByTestId(ids.stateLocked).getByTestId(componentTestIds.stateLockIcon),
  ).toBeVisible();
  await expect(screen.getByTestId(ids.stop)).toHaveAccessibleDescription(
    'Stops the agent and unlocks the state.',
  );
  await expect(screen.getByTestId(ids.stop)).toHaveAttribute(
    'title',
    'Stops the agent and unlocks the state.',
  );
});

test('AgentPanel_WhenTheAgentMovedTheItem_ShouldShowFromAndTo', async ({ mount, page }) => {
  const text = 'Next state: Review. Moved from Active to Review.';
  await stubPanel(page, {
    visible: true,
    availability: canStart,
    sessions: [
      ended('s2', { automationResult: { ok: true, text } }),
      ended('s1', { automationResult: { ok: false, text: 'The agent named no next state.' } }),
    ],
  });
  const screen = await mountWith(mount, page);

  const results = screen.getByTestId(ids.result);
  await expect(results).toHaveCount(2);
  await expect(results.nth(0)).toHaveText(text);
  await expect(results.nth(0)).toHaveAttribute('data-ok', 'true');
  // An earlier session says it while it is still folded.
  await expect(results.nth(1)).toBeVisible();
  await expect(results.nth(1)).toHaveAttribute('data-ok', 'false');
  // The earlier session's box keeps clear of the chips above it.
  const chip = await screen.getByTestId(ids.state).nth(1).boundingBox();
  const box = await results.nth(1).boundingBox();
  expect(box!.y - (chip!.y + chip!.height)).toBeGreaterThanOrEqual(8);
  expect(box!.y - (chip!.y + chip!.height)).toBeLessThanOrEqual(14);
  const edge = (index: number) =>
    results.nth(index).evaluate((node) => getComputedStyle(node).borderLeftColor);
  expect(await edge(0)).not.toBe(await edge(1));
  await expect(screen.getByTestId(ids.stateLocked)).toHaveCount(0);
});

test('AgentPanel_WhenTheAgentNamedAnUnknownState_ShouldShowItAsPlainText', async ({
  mount,
  page,
}) => {
  const text =
    'The agent asked for “<img src=x> **Done** [go](http://x)”, which is not a state of this User Story. The item stayed in Active.';
  await stubPanel(page, {
    visible: true,
    availability: canStart,
    sessions: [ended('s1', { automationResult: { ok: false, text } })],
  });
  const screen = await mountWith(mount, page);

  await expect(screen.getByTestId(ids.result)).toHaveText(text);
  await expect(screen.getByTestId(ids.result).locator('img, strong, a')).toHaveCount(0);
});

test('AgentPanel_WhenAMoveStartedNoAgent_ShouldSayWhy', async ({ mount, page }) => {
  const notice = 'The move to Active started no agent. The project has no repository.';
  await stubPanel(page, {
    visible: true,
    availability: canStart,
    sessions: [],
    automationNotice: notice,
  });
  const screen = await mountWith(mount, page);

  await expect(screen.getByTestId(ids.notice)).toHaveText(notice);
});

test('AgentPanel_WhenTheSessionWasStartedByHand_ShouldLookAsBefore', async ({ mount, page }) => {
  await stubPanel(page, {
    visible: true,
    availability: cannotStart,
    sessions: [session('s1', { stateLocked: false, automationResult: null })],
    automationNotice: null,
  });
  const screen = await mountWith(mount, page);

  await expect(screen.getByTestId(ids.stop)).toBeVisible();
  await expect(screen.getByTestId(ids.stop)).not.toHaveAttribute('title');
  await expect(screen.getByTestId(ids.stateLocked)).toHaveCount(0);
  await expect(screen.getByTestId(ids.result)).toHaveCount(0);
  await expect(screen.getByTestId(ids.notice)).toHaveCount(0);
});

// The item as the server has it while its automation runs: the lock names the session s1. `unlock` takes it away.
async function mountLocked(
  mount: Parameters<typeof mountWith>[0],
  page: Parameters<typeof stubComments>[0],
) {
  let lock: typeof stateLock | null = { ...stateLock, sessionId: 's1' };
  await stubApi(page, story);
  await stubComments(page, mei, []);
  await page.route('**/api/projects/p1/work-items/by-key/*', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ ...story, stateLock: lock }),
    }),
  );
  const screen = await mount(<WorkItemDetailsHarness itemKey="SHIP-141" />, route);
  return { screen, unlock: () => (lock = null) };
}

test('AgentPanel_WhenTheSessionHoldsTheState_ShouldSayWhichMoveStartedIt', async ({
  mount,
  page,
}) => {
  await stubPanel(page, {
    visible: true,
    availability: cannotStart,
    sessions: [session('s1', { stateLocked: true }), ended('s0')],
  });
  const { screen } = await mountLocked(mount, page);

  await expect(screen.getByTestId(ids.started).nth(0)).toHaveText(
    'Started 15 minutes ago by New → Active',
  );
  await expect(screen.getByTestId(ids.started).nth(1)).toHaveText('Started 15 minutes ago');
});

test('AgentPanel_WhenStopUnlocksTheItem_ShouldTakeTheLockBarAway', async ({ mount, page }) => {
  await stubPanel(page, {
    visible: true,
    availability: cannotStart,
    sessions: [session('s1', { stateLocked: true })],
  });
  const { screen, unlock } = await mountLocked(mount, page);
  await expect(screen.getByTestId(componentTestIds.stateLockBar)).toBeVisible();

  unlock();
  await screen.getByTestId(ids.stop).click();

  await expect(screen.getByTestId(componentTestIds.stateLockBar)).toHaveCount(0);
});

test('AgentPanel_WhenStoppedFromTheKeyboard_ShouldKeepTheFocusInThePanel', async ({
  mount,
  page,
}) => {
  await stubPanel(page, { visible: true, availability: cannotStart, sessions: [session('s1')] });
  const screen = await mountWith(mount, page);

  await screen.getByTestId(ids.stop).press('Enter');

  await expect(screen.getByTestId(ids.stopping)).toBeVisible();
  await expect(screen.getByTestId(ids.panel).locator('h2')).toBeFocused();
});

test('AgentPanel_WhenTheNoticeSaysWhyStartIsBlocked_ShouldSayItOnce', async ({ mount, page }) => {
  const message = "This project has no repository. Add its URL in the project's General settings.";
  await stubPanel(page, {
    visible: true,
    availability: { canStart: false, reason: 'noRepository', message, warning: null },
    sessions: [],
    automationNotice: `The move to Active started no agent. ${message}`,
  });
  const screen = await mountWith(mount, page);

  await expect(screen.getByTestId(ids.notice)).toContainText(message);
  await expect(screen.getByTestId(ids.startBlocked)).toHaveCount(0);
});

test('AgentPanel_WhenTheNoticeSaysSomethingElse_ShouldStillSayWhyStartIsBlocked', async ({
  mount,
  page,
}) => {
  const message = 'No agent connection is set up.';
  await stubPanel(page, {
    visible: true,
    availability: { canStart: false, reason: 'noConnection', message, warning: null },
    sessions: [],
    automationNotice: 'Claude has not confirmed the stop yet.',
  });
  const screen = await mountWith(mount, page);

  await expect(screen.getByTestId(ids.notice)).toBeVisible();
  await expect(screen.getByTestId(ids.startBlocked)).toHaveText(message);
});
