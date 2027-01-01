import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { stubDemoViewer, viewerRoute } from '../ct/demoLinks';
import { designTestIds as ids } from '../testIds';

for (const theme of ['light', 'dark'] as const) {
  test(`MockupViewer_WhenFeatureHasADemo_ShouldMatchItsScreenshot_${theme}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
    await stubDemoViewer(page);
    await mount(<AppRoutes />, viewerRoute);

    await expect(page.getByTestId(ids.mockupWatchDemo)).toBeVisible();
    await expect(page.getByTestId(ids.mockupOpenTab)).toBeVisible();
    await expect(page.getByTestId(ids.mockupHeader)).toHaveScreenshot(
      `mockup-viewer-demo.${theme}.png`,
      { animations: 'disabled' },
    );
  });
}
