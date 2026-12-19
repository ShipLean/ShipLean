import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { designReviewTestIds as ids } from '../testIds';
import { reviewRoute, stubReview } from './stubReview';

// The route sweep never opens a sheet, so this is its touch rule (docs/testing.md, Phone tests) with each sheet open:
// every visible button and link is at least 32x32.
const MIN = 32;

async function tooSmall(page: Parameters<typeof stubReview>[0]): Promise<string[]> {
  return page.getByTestId(ids.sheet).evaluate((sheet, min) => {
    const found: string[] = [];
    for (const el of sheet.querySelectorAll<HTMLElement>('button, a[href], [role=button]')) {
      const r = el.getBoundingClientRect();
      if (r.width === 0 || r.height === 0 || getComputedStyle(el).visibility === 'hidden') continue;
      if (r.width < min || r.height < min) {
        const name = el.dataset.testid ?? el.textContent.trim().slice(0, 20);
        found.push(`${name}: ${String(Math.round(r.width))}x${String(Math.round(r.height))}`);
      }
    }
    return found;
  }, MIN);
}

test('Sheets_OnAPhone_WhenAnswersOpen_ShouldMeetTheTouchRule', async ({ mount, page }) => {
  await stubReview(page, 'send');
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  await page.getByTestId(ids.mobileAnswers).click();
  await expect(page.getByTestId(ids.answerShow).first()).toBeVisible();
  expect(await tooSmall(page)).toEqual([]);
});

test('Sheets_OnAPhone_WhenCommentsOpenWithAThread_ShouldMeetTheTouchRule', async ({
  mount,
  page,
}) => {
  await stubReview(page, 'v4');
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  await page.getByTestId(ids.mobileComments).click();
  await expect(page.getByTestId(ids.resolvedToggle)).toBeVisible();
  await page.getByTestId(ids.pinRow).first().getByRole('button').click();
  await expect(page.getByTestId(ids.thread).first()).toBeVisible();
  expect(await tooSmall(page)).toEqual([]);
});

test('Sheets_OnAPhone_WhenAgentOpen_ShouldMeetTheTouchRule', async ({ mount, page }) => {
  await stubReview(page, 'send');
  await mount(<AppRoutes />, { hooksConfig: { route: reviewRoute() } });
  await page.getByTestId(ids.mobileAgent).click();
  await expect(page.getByTestId(ids.sheetTitle)).toHaveText('Agent');
  expect(await tooSmall(page)).toEqual([]);
});
