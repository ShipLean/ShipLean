import { expect, test } from '@playwright/experimental-ct-react';
import { atCapacityPanel, capacityPanel } from '../../features/agentPanel/ct/capacityFixtures';
import { mountPanel, stubPanel } from '../../features/agentPanel/ct/capacityStubs';
import { agentPanelTestIds as ids } from '../../features/agentPanel/testIds';

// The Agent panel's capacity states (SHIP-2698), the panel alone at desktop width, as the mock-ups show it: B1
// agent-panel-capacity, B2 cursor-panel-retry-failed, B3 cursor-panel-at-limit (design/screens/*.light.png). Regenerate with
// scripts/update-page-shots.sh agentPanelCapacity --sheet.

const refusal =
  'The agent platform still has no room: pool eu-build has no free workers (8 of 8 busy). Try again when a session ends.';

const shots = [
  {
    name: 'agent-panel-capacity',
    panel: capacityPanel,
    act: async () => undefined,
  },
  {
    name: 'cursor-panel-retry-failed',
    panel: capacityPanel,
    refuse: refusal,
    act: async (page: Parameters<Parameters<typeof test>[2]>[0]['page']) => {
      await page.getByTestId(ids.retry).click();
      await expect(page.getByTestId(ids.actionError)).toHaveText(refusal);
    },
  },
  {
    name: 'cursor-panel-at-limit',
    panel: atCapacityPanel,
    act: async () => undefined,
  },
];

for (const shot of shots) {
  for (const theme of ['light', 'dark'] as const) {
    test(`Panel_WhenOpened_ShouldMatchItsScreenshot_${shot.name}_${theme}`, async ({
      mount,
      page,
    }) => {
      await page.setViewportSize({ width: 1440, height: 900 });
      await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
      await stubPanel(page, shot.panel, shot.refuse);
      await mountPanel(mount, page);
      const panel = page.getByTestId(ids.panel);
      await expect(panel).toBeVisible();
      await shot.act(page);
      await page.mouse.move(0, 0);

      await expect(panel).toHaveScreenshot(`${shot.name}.${theme}.png`, { animations: 'disabled' });
    });
  }
}
