import { expect, test } from '@playwright/experimental-ct-react';
import { sprintsTestIds } from '../../sprints/testIds';
import { settingsTestIds as ids } from '../testIds';
import { SettingsDraftHarness } from './ct/SettingsDraftHarness';
import { running, stubSprintsSwitch } from './ct/sprintsSwitchStubs';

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
    await expect(view.getByTestId(ids.settingsIndexRow).first()).toContainText(
      'Name, description, working days, sprints and estimates',
    );
  });
}

test('SprintsSwitch_WhenUntickedOnAPhone_ShouldShowTheStopAndCloseTheSprint', async ({
  mount,
  page,
}) => {
  await stubSprintsSwitch(page, { toClose: [running] });
  const view = await mount(<SettingsDraftHarness role="admin" />, {
    hooksConfig: { route: '/p/SHIP/settings/general' },
  });

  await view.getByTestId(ids.sprintsEnabled).uncheck();

  const stop = view.getByTestId(ids.sprintStop);
  await expect(stop).toContainText('Sprint 24 is still running');
  const close = view.getByTestId(ids.sprintStopClose);
  for (const button of [close, view.getByTestId(ids.sprintStopCancel)]) {
    await button.scrollIntoViewIfNeeded();
    await expect(button).toBeInViewport({ ratio: 1 });
    expect((await button.boundingBox())?.height).toBeGreaterThanOrEqual(32); // --touch-target
  }

  await close.click();
  await page.getByTestId(sprintsTestIds.endApply).click();

  await expect(stop).toHaveCount(0);
});
