import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { demosTestIds as ids } from '../../demos/testIds';
import { demoSettings, demoSettingsRoute, stubDemoSettingsPage } from './ct/sprintlessSettings';

for (const theme of ['light', 'dark'] as const) {
  test(`DemosPhone_WhenSprintsOff_ShouldFitAndMatchItsScreenshot_${theme}`, async ({
    mount,
    page,
  }) => {
    expect(page.viewportSize()?.width, 'phone shots run only in the CT phone project').toBe(390);
    await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
    await stubDemoSettingsPage(page, { sprintsEnabled: false });
    await mount(<AppRoutes />, demoSettingsRoute);

    await expect(page.getByTestId(ids.demoSettingsSprintless)).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(390);
    await expect(page.getByTestId(ids.demoSettingsPanel)).toHaveScreenshot(
      `settings-demos-sprintless-phone.${theme}.png`,
      { animations: 'disabled' },
    );
  });
}

for (const theme of ['light', 'dark'] as const) {
  test(`DemosPhone_WhenSprintsOffAndAgentNotReady_ShouldFitAndMatchItsScreenshot_${theme}`, async ({
    mount,
    page,
  }) => {
    expect(page.viewportSize()?.width, 'phone shots run only in the CT phone project').toBe(390);
    await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
    await stubDemoSettingsPage(page, {
      sprintsEnabled: false,
      settings: {
        ...demoSettings,
        agentCheck: {
          ready: false,
          block: 'noConnection',
          message:
            "This project has no agent connection. Choose one in the project's General settings.",
        },
      },
    });
    await mount(<AppRoutes />, demoSettingsRoute);

    await expect(page.getByTestId(ids.demoSettingsAutomaticBlocked)).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(390);
    await expect(page.getByTestId(ids.demoSettingsPanel)).toHaveScreenshot(
      `settings-demos-sprintless-blocked-phone.${theme}.png`,
      { animations: 'disabled' },
    );
  });
}
