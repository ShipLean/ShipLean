import { expect, test } from '@playwright/experimental-ct-react';
import { capacityPanel } from '../../features/agentPanel/ct/capacityFixtures';
import { mountPanel, stubPanel } from '../../features/agentPanel/ct/capacityStubs';
import { agentPanelTestIds as ids } from '../../features/agentPanel/testIds';

// B4, the capacity end at 390×844 (design/screens/cursor-panel-capacity-phone.*.png). Regenerate with
// scripts/update-page-shots.sh agentPanelCapacity --sheet.

for (const theme of ['light', 'dark'] as const) {
  test(`Panel_WhenOpenedOnAPhone_ShouldMatchItsScreenshot_cursor-panel-capacity-phone_${theme}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
    await stubPanel(page, capacityPanel);
    await mountPanel(mount, page);
    const panel = page.getByTestId(ids.panel);
    await expect(panel).toBeVisible();
    await page.mouse.move(0, 0);

    await expect(panel).toHaveScreenshot(`cursor-panel-capacity-phone.${theme}.png`, {
      animations: 'disabled',
    });
  });
}
