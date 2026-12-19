import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { AppRoutes } from '../../../AppRoutes';
import { designReviewTestIds as ids } from '../testIds';
import { realtimeTestIds } from '../../realtime/testIds';
import { stubHub } from '../../retros/ct/retroFixtures';
import { REVIEW_DESIGN, reviewRoute, stubReview, type ReviewStateName } from '../ct/stubReview';
import { gatePage } from './gatePage';

type Mount = (c: React.JSX.Element, o: { hooksConfig: { route: string } }) => Promise<unknown>;

// The frame must reload only when the page opens, a new version is accepted or the file changes, never because the review
// read was refetched (a write, or a designReviewChanged event). Each test marks the frame's document, so a reload shows as a
// lost mark, and counts the frame mints the server saw.
async function open(page: Page, mount: Mount, state: ReviewStateName, search?: string) {
  const calls = await stubReview(page, state, {
    framePage: gatePage('{ x: 10, y: 10, w: 50, h: 20 }'),
  });
  const hub = await stubHub(page);
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute(undefined, search) } });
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
