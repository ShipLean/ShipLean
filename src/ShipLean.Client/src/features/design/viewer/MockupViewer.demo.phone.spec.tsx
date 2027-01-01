import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { stubDemoViewer, viewerRoute } from '../ct/demoLinks';
import { designTestIds as ids } from '../testIds';

for (const theme of ['light', 'dark'] as const) {
  test(`MockupViewerPhone_WhenFeatureHasADemo_ShouldFitAndMatchItsScreenshot_${theme}`, async ({
    mount,
    page,
  }) => {
    expect(page.viewportSize()?.width, 'phone shots run only in the CT phone project').toBe(390);
    await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
    await stubDemoViewer(page);
    await mount(<AppRoutes />, viewerRoute);

    const button = page.getByTestId(ids.mockupWatchDemo);
    await expect(button).toBeVisible();
    const box = (await button.boundingBox())!;
    expect(box.height).toBeGreaterThanOrEqual(32);
    expect(box.x + box.width).toBeLessThanOrEqual(390);
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(390);
    await expect(page.getByTestId(ids.mockupHeader)).toHaveScreenshot(
      `mockup-viewer-demo-phone.${theme}.png`,
      { animations: 'disabled' },
    );
  });
}
