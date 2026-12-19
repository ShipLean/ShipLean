import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { designReviewTestIds as ids } from '../testIds';
import { reviewRoute, stubReview } from './stubReview';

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
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  const frame = page.getByTestId(ids.frame).contentFrame();
  await expect(frame.locator('#log')).toContainText('"type":"mode"');
  // A valid message, but sent by the app's own window, not the frame's.
  await page.evaluate((message) => window.postMessage(message, '*'), picked);
  await expect(page.getByTestId(ids.card)).toHaveCount(0);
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
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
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
  await page.getByTestId(ids.cardClose).click();
  await expect(page.getByTestId(ids.card)).toHaveCount(0);
});

test('ReviewFrame_WhenAPinIsClicked_ShouldSelectThatComment', async ({ mount, page }) => {
  await stubReview(page, 'rest');
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  const log = page.getByTestId(ids.frame).contentFrame().locator('#log');
  await expect(log).toContainText('"type":"pins"');
  await expect(log).not.toContainText(PIN_ON);
  await page.getByTestId(ids.frame).contentFrame().locator('#send-pin').click();
  // The panel's state selects comment c1: the frame is told to draw its pin on.
  await expect(log).toContainText(PIN_ON);
});
