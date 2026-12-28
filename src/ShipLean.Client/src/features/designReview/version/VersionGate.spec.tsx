import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { AppRoutes } from '../../../AppRoutes';
import { designReviewTestIds as ids } from '../testIds';
import { realtimeTestIds } from '../../realtime/testIds';
import { stubHub } from '../../retros/ct/retroFixtures';
import { REVIEW_DESIGN, reviewRoute, stubReview } from '../ct/stubReview';
import { gatePage } from './gatePage';

const PAGE = gatePage('{ x: 10, y: 10, w: 50, h: 20 }');

async function open(
  page: Page,
  mount: (
    c: React.JSX.Element,
    o: { hooksConfig: { fullWindow: true; route: string } },
  ) => Promise<unknown>,
  framePage = PAGE,
) {
  const calls = await stubReview(page, 'ready', { framePage });
  const hub = await stubHub(page);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  await expect(page.getByTestId(realtimeTestIds.liveDot)).toHaveAttribute('data-state', 'live');
  await expect(page.getByTestId(ids.version)).toContainText('v3');
  return { calls, hub };
}

// The production trigger: the hub says a new version of this design was added, and the page reads it again.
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

test('VersionGate_WhenIdle_ShouldSwapAndKeepThePlace', async ({ mount, page }) => {
  const { calls, hub } = await open(page, mount);
  const first = page.getByTestId(ids.frame).contentFrame();
  await first.locator('#send-scroll').click();
  await expect(first.locator('#log')).toContainText('"type":"mode"');
  await newVersionArrives(hub);
  await expect(page.getByTestId(ids.version)).toContainText('v4');
  await expect.poll(() => calls.frames.at(-1)?.reopen).toBe(true);
  await expect(page.getByTestId(ids.frame).contentFrame().locator('#log')).toContainText(
    '"type":"goto","y":420',
  );
  await expect(page.getByTestId(ids.versionBanner)).toContainText('v4 is here');
  // The v4 mock-up's line: 2 resolved by the agent, a question on 1, and the newer comment (c4, not sent) lost its part.
  await expect(page.getByTestId(ids.versionBanner)).toContainText(
    'Claude Code resolved 2 comments and has a question on 1. Mei’s newer comment is about text that’s gone.',
  );
  await page.getByTestId(ids.versionDismiss).click();
  await expect(page.getByTestId(ids.versionBanner)).toHaveCount(0);
});

test('VersionGate_WhenWriting_ShouldWaitBehindTheBanner', async ({ mount, page }) => {
  const { calls, hub } = await open(page, mount);
  const frame = page.getByTestId(ids.frame).contentFrame();
  await frame.locator('#send-picked').click();
  await page.getByTestId(ids.cardInput).fill('Half a thought');
  await newVersionArrives(hub);
  await expect(page.getByTestId(ids.versionBanner)).toContainText('v4 is ready');
  await expect(page.getByTestId(ids.version)).toContainText('v3');
  await expect(page.getByTestId(ids.versionBanner)).toContainText(
    'It will show when you post or cancel your comment.',
  );
  expect(calls.frames.some((frame) => frame.reopen)).toBe(false);
  // Posting or cancelling lets it through.
  await page.getByTestId(ids.cardCancel).click();
  await expect(page.getByTestId(ids.version)).toContainText('v4');
});

test('VersionGate_WhenWritingEnds_ShouldSwap', async ({ mount, page }) => {
  const { hub } = await open(page, mount);
  await page.getByTestId(ids.frame).contentFrame().locator('#send-picked').click();
  await page.getByTestId(ids.cardInput).fill('Half a thought');
  await newVersionArrives(hub);
  await expect(page.getByTestId(ids.versionBanner)).toContainText('v4 is ready');
  await page.getByTestId(ids.cardInput).fill('');
  await expect(page.getByTestId(ids.version)).toContainText('v4');
  await expect(page.getByTestId(ids.versionBanner)).toContainText('v4 is here');
});

test('VersionGate_WhenShowNowIsChosen_ShouldSwapAndKeepTheDraft', async ({ mount, page }) => {
  const { hub } = await open(page, mount);
  await page.getByTestId(ids.frame).contentFrame().locator('#send-picked').click();
  await page.getByTestId(ids.cardInput).fill('Half a thought');
  await newVersionArrives(hub);
  await page.getByTestId(ids.versionSwap).click();
  await expect(page.getByTestId(ids.version)).toContainText('v4');
  await expect(page.getByTestId(ids.cardInput)).toHaveValue('Half a thought');
});

test('VersionGate_WhenAnAnswerWaits_ShouldWait', async ({ mount, page }) => {
  const { calls, hub } = await open(page, mount);
  // The page picks an option for D4; it waits for Confirm.
  await page.getByTestId(ids.frame).contentFrame().locator('#choose').click();
  await expect(page.getByTestId(ids.tabAnswersCount)).toBeVisible();
  await newVersionArrives(hub);
  await expect(page.getByTestId(ids.versionBanner)).toContainText('v4 is ready');
  // No comment is being written, so it says what the answer needs.
  await expect(page.getByTestId(ids.versionBanner)).toContainText(
    'It will show when you confirm or clear your answer.',
  );
  expect(calls.frames.some((frame) => frame.reopen)).toBe(false);
});

test('VersionGate_WhenShowNowAndThePartIsGone_ShouldKeepTheGoneCardWithTheDraft', async ({
  mount,
  page,
}) => {
  const { hub } = await open(page, mount, gatePage('null'));
  await page.getByTestId(ids.frame).contentFrame().locator('#send-picked').click();
  await page.getByTestId(ids.cardInput).fill('Half a thought');
  await newVersionArrives(hub);
  await page.getByTestId(ids.versionSwap).click();
  await expect(page.getByTestId(ids.version)).toContainText('v4');
  await expect(page.getByTestId(ids.card)).toBeVisible();
  await expect(page.getByTestId(ids.card)).toContainText("This part isn't in this version");
  await expect(page.getByTestId(ids.cardInput)).toHaveValue('Half a thought');
  // At the frame's top-right.
  const host = await page.getByTestId(ids.frameHost).boundingBox();
  const card = await page.getByTestId(ids.card).boundingBox();
  expect(host).not.toBeNull();
  expect(card).not.toBeNull();
  if (host === null || card === null) return;
  expect(host.x + host.width - (card.x + card.width)).toBeLessThan(40);
  expect(card.y - host.y).toBeLessThan(40);
});
