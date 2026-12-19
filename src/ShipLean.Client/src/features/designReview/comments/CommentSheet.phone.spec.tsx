import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { AppRoutes } from '../../../AppRoutes';
import { designReviewTestIds as ids } from '../testIds';
import { reviewRoute, stubComment, stubReview } from '../ct/stubReview';

const anchor = {
  selector: '#cost-card',
  name: null,
  textStart: null,
  textEnd: null,
  quote: 'Cost: takes space',
  snippet: '',
};

const fromFrame = (page: Page, message: Record<string, unknown>) =>
  page
    .getByTestId(ids.frame)
    .contentFrame()
    .locator('body')
    .evaluate((_, m) => parent.postMessage({ sl: 1, ...m }, '*'), message);

const pick = (page: Page) =>
  fromFrame(page, { type: 'picked', anchor, rect: { x: 1, y: 1, w: 5, h: 5 } });

test('CommentSheet_OnAPhone_ShouldPost', async ({ mount, page }) => {
  await stubReview(page, 'rest');
  const bodies: unknown[] = [];
  await page.route('**/api/work-items/*/design/comments', (route) => {
    bodies.push(route.request().postDataJSON());
    return route.fulfill({ json: stubComment({ id: 'c1' }) });
  });
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  await pick(page);
  await expect(page.getByTestId(ids.sheetTitle)).toHaveText('Comments');
  await page.getByTestId(ids.cardInput).fill('From the phone');
  await page.getByTestId(ids.cardPost).click();
  // The composer closes once posted (the thread is in the Comments list, E4's tab).
  await expect(page.getByTestId(ids.card)).toHaveCount(0);
  expect(bodies).toHaveLength(1);
  expect(bodies[0]).toMatchObject({ anchor, body: 'From the phone' });
});

test('CommentSheet_OnAPhone_WhenAChoiceSwitchesSheets_ShouldKeepTheDraft', async ({
  mount,
  page,
}) => {
  await stubReview(page, 'rest');
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  await pick(page);
  await page.getByTestId(ids.cardInput).fill('half written on a phone');
  await fromFrame(page, { type: 'choice', q: 'D4', value: 'recommended', label: 'x' });
  await expect(page.getByTestId(ids.sheetTitle)).toHaveText('Answers');
  await expect(page.getByTestId(ids.card)).toHaveCount(0);
  await page.getByTestId(ids.sheetClose).click();
  await page.getByTestId(ids.mobileComments).click();
  await expect(page.getByTestId(ids.cardInput)).toHaveValue('half written on a phone');
});
