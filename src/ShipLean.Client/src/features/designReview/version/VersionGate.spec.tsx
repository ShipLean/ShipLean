import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { AppRoutes } from '../../../AppRoutes';
import { designReviewTestIds as ids } from '../testIds';
import { FIXTURE_PAGE, reviewRoute, stubReview } from '../ct/stubReview';

// The fixture page plus buttons that report a scroll to 420 and pick D4; like the real bridge it answers `track` with a rect.
const PAGE = FIXTURE_PAGE.replace(
  '<pre id="log">',
  '<button id="send-scroll" type="button">scroll</button><button id="choose" type="button">choose</button><pre id="log">',
).replace(
  "post({ type: 'ready' });",
  "document.getElementById('send-scroll').onclick = () => post({ type: 'scroll', y: 420 });\ndocument.getElementById('choose').onclick = () => post({ type: 'choice', q: 'D4', value: 'recommended', label: 'x' });\naddEventListener('message', (e) => { if (e.source === parent && e.data && e.data.type === 'track' && e.data.key) post({ type: 'rect', key: e.data.key, rect: { x: 10, y: 10, w: 50, h: 20 }, vh: 600 }); });\npost({ type: 'ready' });",
);

async function open(
  page: Page,
  mount: (c: React.JSX.Element, o: { hooksConfig: { route: string } }) => Promise<unknown>,
) {
  const calls = await stubReview(page, 'ready', { framePage: PAGE });
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  await expect(page.getByTestId(ids.version)).toContainText('v3');
  return calls;
}

// The read comes again as it does after a designReviewChanged event: this tab regains focus.
const newVersionArrives = (page: Page) =>
  page.evaluate(() => {
    window.dispatchEvent(new Event('focus'));
    document.dispatchEvent(new Event('visibilitychange', { bubbles: true }));
  });

test('VersionGate_WhenIdle_ShouldSwapAndKeepThePlace', async ({ mount, page }) => {
  const calls = await open(page, mount);
  const first = page.getByTestId(ids.frame).contentFrame();
  await first.locator('#send-scroll').click();
  await expect(first.locator('#log')).toContainText('"type":"mode"');
  await newVersionArrives(page);
  await expect(page.getByTestId(ids.version)).toContainText('v4');
  await expect.poll(() => calls.frames.map((frame) => frame.reopen)).toEqual([false, true]);
  await expect(page.getByTestId(ids.frame).contentFrame().locator('#log')).toContainText(
    '"type":"goto","y":420',
  );
  await expect(page.getByTestId(ids.versionBanner)).toContainText('v4 is here');
  await page.getByTestId(ids.versionDismiss).click();
  await expect(page.getByTestId(ids.versionBanner)).toHaveCount(0);
});

test('VersionGate_WhenWriting_ShouldWaitBehindTheBanner', async ({ mount, page }) => {
  const calls = await open(page, mount);
  const frame = page.getByTestId(ids.frame).contentFrame();
  await frame.locator('#send-picked').click();
  await page.getByTestId(ids.cardInput).fill('Half a thought');
  await newVersionArrives(page);
  await expect(page.getByTestId(ids.versionBanner)).toContainText('v4 is ready');
  await expect(page.getByTestId(ids.version)).toContainText('v3');
  expect(calls.frames).toHaveLength(1);
  // Posting or cancelling lets it through.
  await page.getByTestId(ids.cardCancel).click();
  await expect(page.getByTestId(ids.version)).toContainText('v4');
});

test('VersionGate_WhenWritingEnds_ShouldSwap', async ({ mount, page }) => {
  await open(page, mount);
  await page.getByTestId(ids.frame).contentFrame().locator('#send-picked').click();
  await page.getByTestId(ids.cardInput).fill('Half a thought');
  await newVersionArrives(page);
  await expect(page.getByTestId(ids.versionBanner)).toContainText('v4 is ready');
  await page.getByTestId(ids.cardInput).fill('');
  await expect(page.getByTestId(ids.version)).toContainText('v4');
  await expect(page.getByTestId(ids.versionBanner)).toContainText('v4 is here');
});

test('VersionGate_WhenShowNowIsChosen_ShouldSwapAndKeepTheDraft', async ({ mount, page }) => {
  await open(page, mount);
  await page.getByTestId(ids.frame).contentFrame().locator('#send-picked').click();
  await page.getByTestId(ids.cardInput).fill('Half a thought');
  await newVersionArrives(page);
  await page.getByTestId(ids.versionSwap).click();
  await expect(page.getByTestId(ids.version)).toContainText('v4');
  await expect(page.getByTestId(ids.cardInput)).toHaveValue('Half a thought');
});

test('VersionGate_WhenAnAnswerWaits_ShouldWait', async ({ mount, page }) => {
  const calls = await open(page, mount);
  // The page picks an option for D4; it waits for Confirm.
  await page.getByTestId(ids.frame).contentFrame().locator('#choose').click();
  await expect(page.getByTestId(ids.tabAnswersCount)).toBeVisible();
  await newVersionArrives(page);
  await expect(page.getByTestId(ids.versionBanner)).toContainText('v4 is ready');
  expect(calls.frames).toHaveLength(1);
});
