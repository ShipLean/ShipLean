import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { AppRoutes } from '../../../AppRoutes';
import { designReviewTestIds as ids } from '../testIds';
import { reviewRoute, reviewStates, stubComment, stubReview } from '../ct/stubReview';

const fromFrame = (page: Page, message: Record<string, unknown>) =>
  page
    .getByTestId(ids.frame)
    .contentFrame()
    .locator('body')
    .evaluate((_, m) => parent.postMessage({ sl: 1, ...m }, '*'), message);

test('CommentsTab_OnAPhone_WhenAComment_IsTapped_ShouldOpenItsThreadInTheList', async ({
  mount,
  page,
}) => {
  await stubReview(page, 'v4');
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  await page.getByTestId(ids.mobileComments).click();
  const row = page.getByTestId(ids.pinRow).filter({ hasText: 'Say which steps' });
  await expect(row.getByTestId(ids.thread)).toHaveCount(0);
  await row.getByRole('button').first().click();
  await expect(row.getByTestId(ids.thread)).toBeVisible();
  await expect(row).toHaveAttribute('data-selected', 'true');
  // An outdated comment's thread opens in the sheet too, with what it was left on.
  await fromFrame(page, { type: 'pins', found: ['c3'], missing: ['c4'] });
  await expect(page.getByTestId(ids.outdatedRow)).toHaveCount(1);
});

test('CommentsTab_OnAPhone_WhenOpenAgainFails_ShouldShowTheErrorInTheSheet', async ({
  mount,
  page,
}) => {
  await stubReview(page, 'v4');
  await page.route('**/api/work-items/*/design/comments/*/reopen', (route) =>
    route.fulfill({
      status: 500,
      contentType: 'application/json',
      body: '{"error":"x","code":"internal"}',
    }),
  );
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  await page.getByTestId(ids.mobileComments).click();
  await page
    .getByTestId(ids.pinRow)
    .filter({ hasText: 'Finish setting up card' })
    .getByTestId(ids.pinReopen)
    .click();
  await expect(page.getByTestId(ids.sheet).getByTestId(ids.pinReopenError)).toBeVisible();
});

test('CommentsTab_OnAPhone_WhenACommentIsPosted_ShouldOpenItInTheList', async ({ mount, page }) => {
  await stubReview(page, 'rest');
  const posted = stubComment({ id: 'c9', body: 'From the phone' });
  let wrote = false;
  await page.route(
    (url) => url.pathname === '/api/projects/p1/design/reviews/SHIP-104',
    (route) => {
      const read = reviewStates.rest();
      if (wrote) read.comments.push(posted);
      return route.fulfill({ json: read });
    },
  );
  await page.route('**/api/work-items/*/design/comments', (route) => {
    wrote = true;
    return route.fulfill({ json: posted });
  });
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  await fromFrame(page, {
    type: 'picked',
    anchor: posted.anchor,
    rect: { x: 1, y: 1, w: 5, h: 5 },
  });
  await page.getByTestId(ids.cardInput).fill('From the phone');
  await page.getByTestId(ids.cardPost).click();
  const row = page.getByTestId(ids.pinRow).filter({ hasText: 'From the phone' });
  await expect(row).toHaveAttribute('data-selected', 'true');
  await expect(row.getByTestId(ids.thread)).toBeVisible();
});
