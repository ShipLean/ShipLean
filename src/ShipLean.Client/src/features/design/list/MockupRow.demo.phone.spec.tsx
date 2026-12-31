import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { designTestIds as ids } from '../testIds';
import { mockupsRoute, stubDemoList } from '../ct/demoLinks';

for (const theme of ['light', 'dark'] as const) {
  test(`MockupRowPhone_WhenFeatureHasADemo_ShouldFitAndMatchItsScreenshot_${theme}`, async ({
    mount,
    page,
  }) => {
    expect(page.viewportSize()?.width, 'phone shots run only in the CT phone project').toBe(390);
    await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
    await stubDemoList(page);
    await mount(<AppRoutes />, mockupsRoute);

    const link = page.getByTestId(ids.listRowDemo);
    await expect(link).toBeVisible();
    const box = (await link.boundingBox())!;
    expect(box.height).toBeGreaterThanOrEqual(32);
    expect(box.x + box.width).toBeLessThanOrEqual(390);
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(390);
    const shipped = page.getByTestId(ids.listRow).filter({ has: link });
    await expect(shipped).toHaveScreenshot(`mockup-row-demo-phone.${theme}.png`, {
      animations: 'disabled',
    });
  });
}
