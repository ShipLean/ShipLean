import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { AppRoutes } from '../../../AppRoutes';
import { designReviewTestIds as ids } from '../testIds';
import { realtimeTestIds } from '../../realtime/testIds';
import { stubHub } from '../../retros/ct/retroFixtures';
import {
  REVIEW_DESIGN,
  reviewRoute,
  reviewStates,
  stubReview,
  type ReviewStateName,
} from '../ct/stubReview';
import type { DesignReviewDto } from '@shiplean/core/api/designReview';
import { designTestIds } from '../../design/testIds';
import { gatePage } from './gatePage';

type Mount = (
  c: React.JSX.Element,
  o: { hooksConfig: { fullWindow: true; route: string } },
) => Promise<unknown>;

// The frame must reload only when the page opens, a new version is accepted or the file changes, never because the review
// read was refetched (a write, or a designReviewChanged event). Each test marks the frame's document, so a reload shows as a
// lost mark, and counts the frame mints the server saw.
async function open(
  page: Page,
  mount: Mount,
  state: ReviewStateName,
  search?: string,
  review?: DesignReviewDto,
) {
  const calls = await stubReview(page, state, {
    review,
    framePage: gatePage('{ x: 10, y: 10, w: 50, h: 20 }'),
  });
  const hub = await stubHub(page);
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: reviewRoute(undefined, search) },
  });
  await expect(page.getByTestId(realtimeTestIds.liveDot)).toHaveAttribute('data-state', 'live');
  const frame = page.getByTestId(ids.frame).contentFrame();
  await expect(frame.locator('#send-picked')).toBeVisible();
  await frame.locator('body').evaluate(() => {
    (window as unknown as { __kept: boolean }).__kept = true;
  });
  const kept = () =>
    page
      .getByTestId(ids.frame)
      .contentFrame()
      .locator('body')
      .evaluate(() => (window as unknown as { __kept?: boolean }).__kept === true);
  return { calls, hub, frame, kept };
}

const newVersionArrives = (hub: { push: (event: object) => Promise<void> }) =>
  hub.push({
    type: 'designReviewChanged',
    projectId: 'p1',
    clientId: null,
    workItemId: 'f1',
    designName: REVIEW_DESIGN,
    change: 'version',
    version: 4,
  });

test('FrameStability_WhenTheReviewIsWrittenTo_ShouldNotReloadTheFrame', async ({ mount, page }) => {
  const { calls, frame, kept } = await open(page, mount, 'threads', '&comment=c1');
  const readsBefore = calls.reads;
  await page.getByTestId(ids.threadReplyInput).fill('Thanks');
  await page.getByTestId(ids.threadReplySend).click();
  await expect.poll(() => calls.reads).toBeGreaterThan(readsBefore);
  await page.getByTestId(ids.threadResolve).click();
  await expect.poll(() => calls.reads).toBeGreaterThan(readsBefore + 1);
  const afterResolve = calls.reads;
  await frame.locator('#send-picked').click();
  await page.getByTestId(ids.cardInput).fill('A new comment');
  await page.getByTestId(ids.cardPost).click();
  await expect.poll(() => calls.reads).toBeGreaterThan(afterResolve);
  const afterPost = calls.reads;
  await frame.locator('#choose').click();
  await page.getByTestId(ids.answerConfirm).click();
  await expect.poll(() => calls.reads).toBeGreaterThan(afterPost);
  expect(calls.frames).toHaveLength(1);
  expect(await kept()).toBe(true);
});

test('FrameStability_WhenAVersionArrivesDuringADraft_ShouldKeepTheFrameUntilShowNow', async ({
  mount,
  page,
}) => {
  const { calls, hub, frame, kept } = await open(page, mount, 'ready');
  await frame.locator('#send-picked').click();
  await page.getByTestId(ids.cardInput).fill('Half a thought');
  const readsBefore = calls.reads;
  await newVersionArrives(hub);
  await expect(page.getByTestId(ids.versionBanner)).toContainText('v4 is ready');
  expect(calls.reads).toBeGreaterThan(readsBefore);
  await expect(page.getByTestId(ids.version)).toContainText('v3');
  expect(calls.frames).toHaveLength(1);
  expect(await kept()).toBe(true);
  await page.getByTestId(ids.versionSwap).click();
  await expect(page.getByTestId(ids.version)).toContainText('v4');
  await expect.poll(() => calls.frames).toHaveLength(2);
  await expect.poll(kept).toBe(false);
});

test('FrameStability_WhenWrittenToAndAVersionArrives_ShouldCountOneOpen', async ({
  mount,
  page,
}) => {
  const { calls, hub, frame } = await open(page, mount, 'ready');
  await frame.locator('#send-picked').click();
  await page.getByTestId(ids.cardInput).fill('A comment');
  await page.getByTestId(ids.cardPost).click();
  await expect(page.getByTestId(ids.thread)).toBeVisible();
  await newVersionArrives(hub);
  await expect(page.getByTestId(ids.version)).toContainText('v4');
  await expect.poll(() => calls.frames).toHaveLength(2);
  // The open is the mint that is not a reopen; the swap's mint says reopen=true.
  expect(calls.frames.filter((mint) => !mint.reopen)).toHaveLength(1);
  expect(calls.frames[1]?.reopen).toBe(true);
});

const REOPEN_RESOLVED = () => {
  const read = reviewStates.threads();
  read.comments[0] = {
    ...read.comments[0],
    resolved: { by: 'Claude', byAgent: true, inVersion: 3, label: '10m ago' },
  };
  return read;
};

test('FrameStability_WhenAThreadIsReopened_ShouldNotReloadTheFrame', async ({ mount, page }) => {
  const { calls, kept } = await open(page, mount, 'threads', '&comment=c1', REOPEN_RESOLVED());
  const readsBefore = calls.reads;
  await page.getByTestId(ids.threadReopen).click();
  await expect.poll(() => calls.writes.filter((path) => path.endsWith('/reopen'))).toHaveLength(1);
  await expect.poll(() => calls.reads).toBeGreaterThan(readsBefore);
  expect(calls.frames).toHaveLength(1);
  expect(await kept()).toBe(true);
});

test('FrameStability_WhenAnAnswerIsSentToTheAgent_ShouldNotReloadTheFrame', async ({
  mount,
  page,
}) => {
  const { calls, kept } = await open(page, mount, 'send');
  const readsBefore = calls.reads;
  await page.getByTestId(ids.tabAgent).click();
  await page.getByTestId(ids.agentSend).click();
  await expect.poll(() => calls.writes.filter((path) => path.endsWith('/batches'))).toHaveLength(1);
  await expect.poll(() => calls.reads).toBeGreaterThan(readsBefore);
  expect(calls.frames).toHaveLength(1);
  expect(await kept()).toBe(true);
});

// A file switch must give the next file a fresh page: the first mint of a file is an open (reopen=false), whatever swap an
// earlier file accepted, and so is switching back.
test('FrameStability_WhenTheFileIsSwitchedAfterASwap_ShouldCountTheNextFileAsAnOpen', async ({
  mount,
  page,
}) => {
  const entry = (id: string, name: string) => ({
    id,
    name,
    sizeBytes: 1200,
    design: true,
    openComments: 0,
    screenMockup: false,
    version: null,
    toAnswer: 0,
  });
  const calls = await stubReview(page, 'ready', {
    framePage: gatePage('{ x: 10, y: 10, w: 50, h: 20 }'),
  });
  await page.route('**/api/projects/p1/design/mockups/SHIP-104', (route) =>
    route.fulfill({
      json: {
        id: 'f1',
        key: 'SHIP-104',
        title: 'A Feature',
        state: { id: 's1', name: 'New', category: 'proposed' },
        label: 'proposed',
        pages: [entry('att-3', REVIEW_DESIGN), entry('att-4', 'other.html')],
        screens: [],
        lastAddedLabel: '17 Dec',
      },
    }),
  );
  const hub = await stubHub(page);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  await expect(page.getByTestId(realtimeTestIds.liveDot)).toHaveAttribute('data-state', 'live');
  await expect.poll(() => calls.frames).toHaveLength(1);
  await newVersionArrives(hub);
  await expect(page.getByTestId(ids.version)).toContainText('v4');
  await expect.poll(() => calls.frames).toHaveLength(2);
  expect(calls.frames[1]?.reopen).toBe(true);
  const options = page.getByTestId(designTestIds.mockupPageOption);
  await options.nth(1).click();
  await expect.poll(() => calls.frames).toHaveLength(3);
  expect(calls.frames[2]?.reopen).toBe(false);
  await options.nth(0).click();
  await expect.poll(() => calls.frames).toHaveLength(4);
  expect(calls.frames[3]?.reopen).toBe(false);
});
