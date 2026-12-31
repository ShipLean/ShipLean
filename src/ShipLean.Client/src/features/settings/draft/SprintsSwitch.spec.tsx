import { expect, test } from '@playwright/experimental-ct-react';
import { sprintsTestIds } from '../../sprints/testIds';
import { settingsTestIds as ids } from '../testIds';
import { SettingsDraftHarness } from './ct/SettingsDraftHarness';
import { running, stubSprintsSwitch } from './ct/sprintsSwitchStubs';

// The sprints switch in Settings > General, and the stop for a sprint that has to be closed first.
const general = { hooksConfig: { route: '/p/SHIP/settings/general' } };

test('SprintsSwitch_WhenUntickedWithARunningSprint_ShouldStopAndCancelShouldTickAgain', async ({
  mount,
  page,
}) => {
  await stubSprintsSwitch(page, { toClose: [running] });
  const view = await mount(<SettingsDraftHarness role="admin" />, general);
  const box = view.getByTestId(ids.sprintsEnabled);
  await expect(view.getByTestId(ids.sprintsSwitchPanel)).toContainText('Plan SHIP in sprints');
  await expect(view.getByTestId(ids.sprintStop)).toHaveCount(0);

  await box.uncheck();

  const stop = view.getByTestId(ids.sprintStop);
  await expect(stop).toContainText('Sprint 24 is still running');
  await expect(stop).toContainText('Close it, then turn sprints off.');
  await expect(view.getByTestId(ids.sprintStopClose)).toHaveText('Close Sprint 24…');
  await expect(view.getByTestId(ids.sprintsSwitchPanel)).toContainText(
    'SHIP will work without sprints.',
  );
  // Not saved yet, so the tab stays.
  await expect(view.getByTestId(ids.tabSprints)).toBeVisible();

  await view.getByTestId(ids.sprintStopCancel).click();

  await expect(box).toBeChecked();
  await expect(view.getByTestId(ids.sprintStop)).toHaveCount(0);
});

test('SprintsSwitch_WhenTheOldestSprintHasEnded_ShouldNameItAsUnfinished', async ({
  mount,
  page,
}) => {
  await stubSprintsSwitch(page, {
    toClose: [{ id: 's-22', name: 'Sprint 22', status: 'past', rolloverStatus: null }, running],
  });
  const view = await mount(<SettingsDraftHarness role="admin" />, general);
  await view.getByTestId(ids.sprintsEnabled).uncheck();

  await expect(view.getByTestId(ids.sprintStop)).toContainText(
    'Sprint 22 still has unfinished work',
  );
});

test('SprintsSwitch_WhenTheSprintIsClosedFromTheStop_ShouldLetTheSaveThrough', async ({
  mount,
  page,
}) => {
  const puts = await stubSprintsSwitch(page, { toClose: [running] });
  const view = await mount(<SettingsDraftHarness role="admin" />, general);
  await view.getByTestId(ids.sprintsEnabled).uncheck();
  await view.getByTestId(ids.sprintStopClose).click();
  await page.getByTestId(sprintsTestIds.endApply).click();

  await expect(view.getByTestId(ids.sprintStop)).toHaveCount(0);
  await view.getByTestId(ids.save).click();

  await expect(view.getByTestId(ids.tabSprints)).toHaveCount(0);
  await expect(view.getByTestId(ids.tabGeneral)).toBeVisible();
  expect(puts.map((p) => p.general.sprintsEnabled)).toEqual([false]);
  // The hidden tab's values go back as they were saved.
  expect(puts[0].sprints).toEqual({
    velocityWindow: 5,
    velocityOverride: 21.5,
    sprintNaming: 'yearQuarterNumber',
  });
});

test('SettingsPage_WhenSaveIsRefused_ShouldSayWhy', async ({ mount, page }) => {
  const refusal = 'Sprint 24 is still running. Close it, then turn sprints off.';
  await stubSprintsSwitch(page, { refusal });
  const view = await mount(<SettingsDraftHarness role="admin" />, general);
  await view.getByTestId(ids.sprintsEnabled).uncheck();
  await expect(view.getByTestId(ids.sprintStop)).toHaveCount(0);

  await view.getByTestId(ids.save).click();

  await expect(view.getByTestId(ids.saveError)).toHaveText(refusal);
  // A sprint started since the box was unticked: the list is read again.
  await expect(view.getByTestId(ids.sprintStop)).toContainText('Sprint 24 is still running');
  await expect(view.getByTestId(ids.tabSprints)).toBeVisible();
});

test('SprintsSwitch_WhenSprintsAreOff_ShouldSendTheSprintsAddressToGeneral', async ({
  mount,
  page,
}) => {
  const puts = await stubSprintsSwitch(page, { sprintsEnabled: false });
  const view = await mount(<SettingsDraftHarness role="admin" />, {
    hooksConfig: { route: '/p/SHIP/settings/sprints' },
  });

  await expect(view.getByTestId(ids.sprintsEnabled)).not.toBeChecked();
  await expect(view.getByTestId(ids.tabSprints)).toHaveCount(0);
  await expect(view.getByTestId(ids.sprintNaming)).toHaveCount(0);
  await expect(view.getByTestId(ids.estimatesPanel)).toBeVisible();

  await view.getByTestId(ids.generalName).fill('Shop');
  await view.getByTestId(ids.save).click();
  await expect(view.getByTestId(ids.unsaved)).toHaveCount(0);
  expect(puts[0].sprints).toEqual({
    velocityWindow: 5,
    velocityOverride: 21.5,
    sprintNaming: 'yearQuarterNumber',
  });
});

test('SprintsSwitch_WhenMember_ShouldShowTheBoxDisabled', async ({ mount, page }) => {
  await stubSprintsSwitch(page, { toClose: [running] });
  const view = await mount(<SettingsDraftHarness role="member" />, general);

  await expect(view.getByTestId(ids.sprintsEnabled)).toBeChecked();
  await expect(view.getByTestId(ids.sprintsEnabled)).toBeDisabled();
});
