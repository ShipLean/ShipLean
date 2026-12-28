import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { designReviewTestIds as ids } from '../testIds';
import { stubAgent } from './agentHarness';
import { REVIEW_ITEM, reviewRoute, reviewStates } from './stubReview';
import type { ReviewStateName } from './stubReview';

async function openAgent(
  page: Parameters<typeof stubAgent>[0],
  mount: (
    c: React.JSX.Element,
    o: { hooksConfig: { fullWindow: true; route: string } },
  ) => Promise<unknown>,
  state: ReviewStateName,
  options: Parameters<typeof stubAgent>[2] = {},
) {
  const stubs = await stubAgent(page, state, options);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  await page.getByTestId(ids.tabAgent).click();
  return stubs;
}

test('AgentTab_ShouldTickEveryNewItemAndLeaveOlderOpenCommentsUnticked', async ({
  mount,
  page,
}) => {
  const read = reviewStates.send();
  const review = {
    ...read,
    agent: { ...read.agent!, nextBatch: ['a1', 'c1', 'c3'], olderOpen: ['c2'] },
  };
  await openAgent(page, mount, 'send', { review });
  const rows = page.getByTestId(ids.agentItem);
  await expect(rows).toHaveCount(4);
  const checks = page.getByTestId(ids.agentNextBatch).locator('input[type=checkbox]');
  await expect(checks.nth(0)).toBeChecked();
  await expect(checks.nth(1)).toBeChecked();
  await expect(checks.nth(2)).not.toBeChecked();
  await expect(checks.nth(3)).toBeChecked();
  // One list: the answer, then the comments in pin order; the older one sits among them, unticked.
  await expect(rows.nth(1)).toContainText('Mei: The × on this card');
  await expect(rows.nth(2)).toContainText('Tom: Where does this come from?');
  await expect(page.getByText('Older open comments')).toHaveCount(0);
});

test('AgentTab_WhenSent_ShouldPostTheTickedIdsAndMessage', async ({ mount, page }) => {
  const { sent } = await openAgent(page, mount, 'send');
  await page.getByTestId(ids.agentNextBatch).locator('input[type=checkbox]').nth(2).uncheck();
  await page.getByTestId(ids.agentMessage).fill('Keep the pictures at this size.');
  await expect(page.getByText('Sends 1 answer and 2 comments')).toBeVisible();
  await page.getByTestId(ids.agentSend).click();
  await expect.poll(() => sent.length).toBe(1);
  expect(sent[0]).toEqual({
    designName: 'setup-choices.html',
    items: ['a1', 'c1', 'c3'],
    message: 'Keep the pictures at this size.',
  });
});

test('AgentTab_WhenWorking_ShouldShowWhatIsWithTheAgentAndWhatCameTooLate', async ({
  mount,
  page,
}) => {
  await openAgent(page, mount, 'working');
  await expect(page.getByTestId(ids.agentStateWorking)).toHaveText('Claude Code is making v4');
  await expect(page.getByTestId(ids.agentWhat)).toHaveText(
    'Priya Shah sent 1 answer and 3 comments. Anything added since then goes in the next batch.',
  );
  await expect(page.getByTestId(ids.agentStateWorking).locator('xpath=..')).toContainText('3m ago');
  await expect(page.getByTestId(ids.agentLate)).toContainText('Mei: Say which choice');
  await expect(page.getByTestId(ids.agentSend)).toHaveCount(0);
  await expect(page.getByTestId(ids.agentStop)).toBeVisible();
});

test('AgentTab_WhenWorkingAndTheUploadArrived_ShouldSayTheVersionIsReturned', async ({
  mount,
  page,
}) => {
  const read = reviewStates.working();
  const agent = read.agent!;
  const review = {
    ...read,
    agent: { ...agent, batches: [{ ...agent.batches[0], returnedVersion: 4 }] },
  };
  await openAgent(page, mount, 'working', { review });
  await expect(page.getByTestId(ids.agentStateWorking)).toHaveText('Claude Code returned v4');
});

test('AgentTab_WhenRefused_ShouldShowTheRelaysMessageAndKeepTheItems', async ({ mount, page }) => {
  await openAgent(page, mount, 'refused', {
    review: {
      ...reviewStates.refused(),
      agent: {
        ...reviewStates.refused().agent!,
        detail: '<b>not bold</b> The relay only acts for people it allows.',
        nextBatch: ['a1', 'c1'],
      },
    },
  });
  await expect(page.getByTestId(ids.agentStateRefused)).toContainText(
    'The agent didn’t take this batch.',
  );
  await expect(page.getByTestId(ids.agentDetail)).toHaveText(
    '<b>not bold</b> The relay only acts for people it allows.',
  );
  await expect(page.getByTestId(ids.agentItem)).toHaveCount(2);
  await expect(page.getByTestId(ids.agentSend)).toHaveText('Try again');
});

test('AgentTab_WhenBusy_ShouldSayTheAgentIsWorking', async ({ mount, page }) => {
  await openAgent(page, mount, 'send', {
    sendError: { status: 409, code: 'design_agent_busy', error: 'busy' },
  });
  await page.getByTestId(ids.agentSend).click();
  await expect(page.getByTestId(ids.agentError)).toHaveText(
    'The agent is working on a batch. Your items wait for the next one.',
  );
  await expect(page.getByTestId(ids.agentItem)).toHaveCount(4);
});

test('AgentTab_WhenEnded_ShouldOfferAFreshStart', async ({ mount, page }) => {
  const waiting = {
    ...reviewStates.send(),
    agent: { ...reviewStates.send().agent!, state: 'waiting' as const },
  };
  const { calls } = await openAgent(page, mount, 'send', { review: waiting });
  await expect(page.getByTestId(ids.agentStateWaiting)).toBeVisible();
  // The read after End says none.
  await page.route(
    (url) => url.pathname === `/api/projects/p1/design/reviews/${REVIEW_ITEM}`,
    (route) =>
      route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify(reviewStates.send()),
      }),
  );
  await page.getByTestId(ids.agentEnd).click();
  await expect(page.getByTestId(ids.agentStateWaiting)).toHaveCount(0);
  await expect(page.getByTestId(ids.agentState)).toHaveAttribute('data-state', 'none');
  await expect(page.getByText('Session ended. The next batch starts a new one.')).toBeVisible();
  await expect(page.getByTestId(ids.agentSend)).toHaveText('Send to agent');
  expect(calls.writes.some((path) => path.endsWith('/session/end'))).toBe(true);
});

test('AgentTab_ShouldKeepTheMessageBoxShort', async ({ mount, page }) => {
  await openAgent(page, mount, 'send');
  const box = await page.getByTestId(ids.agentMessage).boundingBox();
  expect(Math.round(box!.height)).toBe(64);
});

test('AgentTab_WhenNothingIsTickedAndThereIsNoMessage_ShouldDisableSend', async ({
  mount,
  page,
}) => {
  await openAgent(page, mount, 'send');
  const checks = page.getByTestId(ids.agentNextBatch).locator('input[type=checkbox]');
  for (const check of await checks.all()) await check.uncheck();
  await expect(page.getByText('Sends only your message')).toBeVisible();
  await expect(page.getByTestId(ids.agentSend)).toBeDisabled();
  await page.getByTestId(ids.agentMessage).fill('Just a note.');
  await expect(page.getByTestId(ids.agentSend)).toBeEnabled();
});

test('AgentTab_WhenAnIdIsNotInTheRead_ShouldShowItInsteadOfDroppingIt', async ({ mount, page }) => {
  const read = reviewStates.send();
  const review = { ...read, agent: { ...read.agent!, nextBatch: ['a1', 'gone'] } };
  const { sent } = await openAgent(page, mount, 'send', { review });
  await expect(page.getByTestId(ids.agentItem).last()).toContainText('Not in this read any more');
  await page.getByTestId(ids.agentSend).click();
  await expect.poll(() => sent.length).toBe(1);
  expect(sent[0]).toMatchObject({ items: ['a1', 'gone'] });
});

test('AgentTab_WhenBusy_ShouldReadTheReviewAgain', async ({ mount, page }) => {
  await openAgent(page, mount, 'send', {
    sendError: { status: 409, code: 'design_agent_busy', error: 'busy' },
  });
  let reads = 0;
  await page.route(
    (url) => url.pathname === `/api/projects/p1/design/reviews/${REVIEW_ITEM}`,
    (route) => {
      reads += 1;
      return route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify(reviewStates.working()),
      });
    },
  );
  await page.getByTestId(ids.agentSend).click();
  await expect(page.getByTestId(ids.agentState)).toHaveAttribute('data-state', 'working');
  expect(reads).toBeGreaterThan(0);
});

test('AgentTab_WhenFailed_ShouldHaveAHeadlineAndNoEmptyBox', async ({ mount, page }) => {
  const read = reviewStates.send();
  const failed = { ...read, agent: { ...read.agent!, state: 'failed' as const, detail: null } };
  await openAgent(page, mount, 'send', { review: failed });
  await expect(page.getByTestId(ids.agentStateFailed)).toContainText(
    'The agent couldn’t finish this batch.',
  );
  await expect(page.getByTestId(ids.agentDetail)).toHaveCount(0);
});
