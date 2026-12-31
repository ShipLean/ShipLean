import { expect, test } from '@playwright/experimental-ct-react';
import { settingsTestIds as ids } from '../testIds';
import { SettingsDraftHarness } from './ct/SettingsDraftHarness';
import { stubSprintsSwitch } from './ct/sprintsSwitchStubs';

for (const [sprintsEnabled, panes] of [
  [true, 8],
  [false, 7],
] as const) {
  test(`SettingsIndex_WhenSprintsEnabledIs${sprintsEnabled}_ShouldList${panes}Panes`, async ({
    mount,
    page,
  }) => {
    await stubSprintsSwitch(page, { sprintsEnabled });
    const view = await mount(<SettingsDraftHarness role="admin" />, {
      hooksConfig: { route: '/p/SHIP/settings' },
    });

    await expect(view.getByTestId(ids.settingsIndexRow)).toHaveCount(panes);
    await expect(
      view.getByTestId(ids.settingsIndexRow).filter({ hasText: 'Sprints & forecast' }),
    ).toHaveCount(sprintsEnabled ? 1 : 0);
  });
}
