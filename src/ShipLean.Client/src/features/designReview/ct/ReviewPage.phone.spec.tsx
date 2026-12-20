import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { designReviewTestIds as ids } from '../testIds';
import { touchTestIds } from '../../../touch/testIds';
import { quickSearchTestIds } from '../../quickSearch/testIds';
import { reviewRoute, stubReview } from './stubReview';

test('ReviewPage_OnAPhone_ShouldOpenTabsAsSheets', async ({ mount, page }) => {
  await stubReview(page, 'rest');
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  await expect(page.getByTestId(ids.mobileBar)).toBeVisible();
  await expect(page.getByTestId(ids.panel)).toHaveCount(0);
  await expect(page.getByTestId(ids.sheet)).toHaveCount(0);
  await page.getByTestId(ids.mobileComments).click();
  await expect(page.getByTestId(ids.sheet)).toBeVisible();
  await expect(page.getByTestId(ids.sheetTitle)).toHaveText('Comments');
  await expect(page.getByTestId(ids.bodyComments)).toBeAttached();
  await page.getByTestId(ids.sheetClose).click();
  await expect(page.getByTestId(ids.sheet)).toHaveCount(0);
  await page.getByTestId(ids.mobileAnswers).click();
  await expect(page.getByTestId(ids.sheetTitle)).toHaveText('Answers');
  await page.getByTestId(ids.sheetShade).click({ position: { x: 10, y: 10 } });
  await expect(page.getByTestId(ids.sheet)).toHaveCount(0);
});

test('ReviewPage_OnAPhone_WhenNoAgent_ShouldShowTwoButtons', async ({ mount, page }) => {
  await stubReview(page, 'none');
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  await expect(page.getByTestId(ids.mobileAnswers)).toBeVisible();
  await expect(page.getByTestId(ids.mobileComments)).toBeVisible();
  await expect(page.getByTestId(ids.mobileAgent)).toHaveCount(0);
});

test('ReviewPage_OnAPhone_WhenAPartIsPicked_ShouldOpenTheCommentsSheetWithTheCard', async ({
  mount,
  page,
}) => {
  await stubReview(page, 'rest');
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  await page.getByTestId(ids.frame).contentFrame().locator('#send-picked').click();
  await expect(page.getByTestId(ids.sheetTitle)).toHaveText('Comments');
  // The card is in the sheet, not over the design.
  await expect(page.getByTestId(ids.sheet).getByTestId(ids.card)).toBeVisible();
  await expect(page.getByTestId(ids.frameHost).getByTestId(ids.card)).toHaveCount(0);
});

test('ReviewPage_OnAPhone_ShouldPinTheBarToTheBottomAndPutTheToggleInTheHeader', async ({
  mount,
  page,
}) => {
  await stubReview(page, 'rest');
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  const bar = await page.getByTestId(ids.mobileBar).boundingBox();
  const viewport = page.viewportSize();
  expect(bar).not.toBeNull();
  expect(viewport).not.toBeNull();
  if (bar === null || viewport === null) return;
  expect(bar.x).toBe(0);
  expect(bar.width).toBe(viewport.width);
  expect(bar.y + bar.height).toBeGreaterThanOrEqual(viewport.height - 1);
  await expect(page.getByTestId('design-mockup-header').getByTestId(ids.modeToggle)).toBeVisible();
});

test('ReviewPage_OnAPhone_WhenQuickSearchIsOpened_ShouldShowItAboveTheReviewPage', async ({
  mount,
  page,
}) => {
  await stubReview(page, 'rest');
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  await expect(page.getByTestId(ids.mobileBar)).toBeVisible();
  await page.getByTestId(touchTestIds.topBarSearch).click();
  const dialog = page.getByTestId(quickSearchTestIds.dialog);
  await expect(dialog).toBeVisible();
  // The point over the review page's own bar belongs to the dialog, not to the review page under it.
  const bar = await page.getByTestId(ids.mobileBar).boundingBox();
  expect(bar).not.toBeNull();
  if (bar === null) return;
  const onTop = await page.evaluate(
    ([x, y]) =>
      document.elementFromPoint(x ?? 0, y ?? 0)?.closest('[data-testid="quick-search-dialog"]') !==
      null,
    [bar.x + bar.width / 2, bar.y + bar.height / 2],
  );
  expect(onTop).toBe(true);
  await page.getByTestId(quickSearchTestIds.input).click({ timeout: 3000 });
  await expect(page.getByTestId(quickSearchTestIds.input)).toBeFocused();
});
