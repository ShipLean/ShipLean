import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { designReviewTestIds as ids } from '../testIds';
import { FIXTURE_PAGE, replaceInPage, reviewRoute, stubReview } from './stubReview';

// A `pins` message with a pin on (the `mode` message also says "on", so match inside the pins line).
const PIN_ON = /"type":"pins".*"on":true\}/;

const picked = {
  sl: 1,
  type: 'picked',
  anchor: {
    selector: '#evil',
    name: null,
    textStart: null,
    textEnd: null,
    quote: 'not from the frame',
    snippet: '',
  },
  rect: { x: 1, y: 1, w: 1, h: 1 },
};

test('ReviewFrame_WhenAMessageComesFromAnotherWindow_ShouldIgnoreIt', async ({ mount, page }) => {
  await stubReview(page, 'rest');
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  const frame = page.getByTestId(ids.frame).contentFrame();
  await expect(frame.locator('#log')).toContainText('"type":"mode"');
  // A valid message, but sent by the app's own window, not the frame's.
  await page.evaluate((message) => window.postMessage(message, '*'), picked);
  // Messages arrive in order: once the frame's own pin message has been handled, the forged one before it has been too.
  await frame.locator('#send-pin').click();
  await expect(frame.locator('#log')).toContainText(PIN_ON);
  // The pin's own thread card may show (the page answers its track), but the forged pick didn't make a draft.
  await expect(page.getByTestId(ids.cardQuote)).toHaveCount(0);
  // The same kind of message from the frame is accepted.
  await frame.locator('#send-picked').click();
  await expect(page.getByTestId(ids.card)).toBeVisible();
  await expect(page.getByTestId(ids.cardQuote)).toHaveText('Fixture design');
});

test('ReviewFrame_WhenThePageIsPicked_ShouldPlaceTheCardInsideTheFrame', async ({
  mount,
  page,
}) => {
  await stubReview(page, 'rest');
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  // The fixture's rect is at 99999, 99999: far outside the frame.
  await page.getByTestId(ids.frame).contentFrame().locator('#send-picked').click();
  await expect(page.getByTestId(ids.card)).toBeVisible();
  const host = await page.getByTestId(ids.frameHost).boundingBox();
  const card = await page.getByTestId(ids.card).boundingBox();
  expect(host).not.toBeNull();
  expect(card).not.toBeNull();
  if (host === null || card === null) return;
  expect(card.x).toBeGreaterThanOrEqual(host.x - 1);
  expect(card.y).toBeGreaterThanOrEqual(host.y - 1);
  expect(card.x + card.width).toBeLessThanOrEqual(host.x + host.width + 1);
  expect(card.y + card.height).toBeLessThanOrEqual(host.y + host.height + 1);
  await page.getByTestId(ids.cardCancel).click();
  await expect(page.getByTestId(ids.card)).toHaveCount(0);
});

test('ReviewFrame_WhenAPinIsClicked_ShouldSelectThatComment', async ({ mount, page }) => {
  await stubReview(page, 'rest');
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  const log = page.getByTestId(ids.frame).contentFrame().locator('#log');
  await expect(log).toContainText('"type":"pins"');
  await expect(log).not.toContainText(PIN_ON);
  await page.getByTestId(ids.frame).contentFrame().locator('#send-pin').click();
  // The panel's state selects comment c1: the frame is told to draw its pin on.
  await expect(log).toContainText(PIN_ON);
});

test('ReviewFrame_WhenAnotherPartIsPicked_ShouldNotClearTheHighlight', async ({ mount, page }) => {
  await stubReview(page, 'rest');
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  const frame = page.getByTestId(ids.frame).contentFrame();
  const log = frame.locator('#log');
  await frame.locator('#send-picked').click();
  await expect(log).toContainText('"key":"pick"');
  await frame.locator('#send-picked').click();
  await expect(log).toContainText(/"type":"track".*\n.*"type":"track"/);
  await expect(log).not.toContainText('"type":"clear"');
  // Closing the card drops the highlight.
  await page.getByTestId(ids.cardCancel).click();
  await expect(log).toContainText('"type":"clear"');
});

test('ReviewFrame_WhenAPartIsPicked_ShouldSwitchToTheCommentsTab', async ({ mount, page }) => {
  await stubReview(page, 'rest');
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  await expect(page.getByTestId(ids.tabAnswers)).toHaveAttribute('aria-selected', 'true');
  await page.getByTestId(ids.frame).contentFrame().locator('#send-picked').click();
  await expect(page.getByTestId(ids.tabComments)).toHaveAttribute('aria-selected', 'true');
  await expect(page.getByTestId(ids.bodyComments)).toBeAttached();
});

test('ReviewFrame_WhenAPinIsClicked_ShouldSwitchToTheCommentsTab', async ({ mount, page }) => {
  await stubReview(page, 'rest');
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  await page.getByTestId(ids.frame).contentFrame().locator('#send-pin').click();
  await expect(page.getByTestId(ids.tabComments)).toHaveAttribute('aria-selected', 'true');
});

test('ReviewFrame_WhenTheFrameSaysReadyAgain_ShouldHideTheCardUntilTheFirstRect', async ({
  mount,
  page,
}) => {
  // This page holds back the answer to `track` until its button is pressed, and can say `ready` again like a reload at the same URL.
  const held = replaceInPage(
    replaceInPage(
      replaceInPage(
        FIXTURE_PAGE,
        '<pre id="log">',
        '<button id="reready" type="button">reready</button><button id="answer" type="button">answer</button><pre id="log">',
      ),
      "post({ type: 'rect', key: e.data.key, rect: RECT, vh: 600 })",
      '(window.lastKey = e.data.key)',
    ),
    "post({ type: 'ready' });",
    "document.getElementById('reready').onclick = () => post({ type: 'ready' });\ndocument.getElementById('answer').onclick = () => post({ type: 'rect', key: window.lastKey, rect: { x: 20, y: 20, w: 50, h: 20 }, vh: 600 });\npost({ type: 'ready' });",
  );
  await stubReview(page, 'rest', { framePage: held });
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  const frame = page.getByTestId(ids.frame).contentFrame();
  await frame.locator('#send-picked').click();
  await expect(page.getByTestId(ids.card)).toBeVisible();
  await frame.locator('#reready').click();
  await expect(page.getByTestId(ids.card)).toHaveCount(0);
  await frame.locator('#answer').click();
  await expect(page.getByTestId(ids.card)).toBeVisible();
});
