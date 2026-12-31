import { expect, test } from '@playwright/experimental-ct-react';
import { settingsTestIds as ids } from '../testIds';
import { SettingsDraftHarness } from './ct/SettingsDraftHarness';
import { stubSprintsSwitch } from './ct/sprintsSwitchStubs';

// The help under Working days and Public holidays in Settings > General follows the sprints box.
const general = { hooksConfig: { route: '/p/SHIP/settings/general' } };

const WITH = [
  'Used for working days left in a sprint, the days on the burndown, and the start of a new sprint.',
  "Sprint capacity skips this country's public holidays.",
];
const WITHOUT = [
  'Only sprints use these days. They are kept for when sprints are back on.',
  'Only sprint capacity uses this. It is kept for when sprints are back on.',
];

for (const [name, sprintsEnabled, before, after] of [
  ['Unticked', true, WITH, WITHOUT],
  ['Ticked', false, WITHOUT, WITH],
] as const) {
  test(`SprintHelp_WhenTheBoxIs${name}_ShouldChangeBothLines`, async ({ mount, page }) => {
    await stubSprintsSwitch(page, { sprintsEnabled });
    await page.route('**/api/holidays/countries', (route) =>
      route.fulfill({ json: [{ code: 'AU', name: 'Australia' }] }),
    );
    const view = await mount(<SettingsDraftHarness role="admin" />, general);
    await expect(view.getByTestId(ids.holidaysPanel)).toContainText('Australia');

    for (const line of before) await expect(view).toContainText(line);

    await view.getByTestId(ids.sprintsEnabled).click();

    for (const line of after) await expect(view).toContainText(line);
    for (const line of before) await expect(view).not.toContainText(line);
  });
}
