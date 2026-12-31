import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { AppRoutes } from '../../../AppRoutes';
import { pagesTestIds } from '../../pages/testIds';
import { designTestIds as ids } from '../testIds';
import { mockupsRoute, stubDemoList } from '../ct/demoLinks';

const row = (page: Page, key: string) =>
  page.getByTestId(ids.listRow).and(page.locator(`[data-key="${key}"]`));

test('MockupRow_WhenFeatureHasADemo_ShouldLinkToItsPage', async ({ mount, page }) => {
  await stubDemoList(page);
  await mount(<AppRoutes />, mockupsRoute);

  const link = row(page, 'SHIP-105').getByTestId(ids.listRowDemo);
  await expect(link).toHaveText('Demo4:12');
  await expect(link).toHaveAttribute('href', '/p/SHIP/items/SHIP-105/demo');
  await expect(link).toHaveAccessibleName('Demo 4:12, Saved card picker');

  const before = page.url();
  const tab = page.context().waitForEvent('page');
  await link.click({ button: 'middle' });
  await expect(await tab).toHaveURL(/\/p\/SHIP\/items\/SHIP-105\/demo$/);
  expect(page.url()).toBe(before);
  await expect(page.getByTestId(ids.mockupsPage)).toBeVisible();

  await link.click();
  await expect(page.getByTestId(pagesTestIds.featureDemoPage)).toBeVisible();
  await expect(page.getByTestId(ids.mockupPage)).toHaveCount(0);
});

test('MockupRow_WhenThereIsNoDemo_ShouldDrawNoLink', async ({ mount, page }) => {
  await stubDemoList(page);
  await mount(<AppRoutes />, mockupsRoute);

  await expect(row(page, 'SHIP-104').getByTestId(ids.listRowTitle)).toBeVisible();
  await expect(row(page, 'SHIP-104').getByTestId(ids.listRowDemo)).toHaveCount(0);
  await expect(page.getByTestId(ids.listRowDemo)).toHaveCount(1);
});

for (const theme of ['light', 'dark'] as const) {
  test(`MockupRow_WhenFeatureHasADemo_ShouldMatchItsScreenshot_${theme}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
    await stubDemoList(page);
    await mount(<AppRoutes />, mockupsRoute);

    const shipped = row(page, 'SHIP-105');
    await expect(shipped.getByTestId(ids.listRowDemo)).toBeVisible();
    await expect(shipped).toHaveScreenshot(`mockup-row-demo.${theme}.png`, {
      animations: 'disabled',
    });
  });
}
