import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { designReviewTestIds as ids } from '../testIds';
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
