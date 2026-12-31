import { expect, test } from '@playwright/experimental-ct-react';
import { componentTestIds } from '../../../components/testIds';
import { settingsTestIds as ids } from '../testIds';
import { EstimateUnitHarness } from './ct/EstimateUnitHarness';
import { stubEstimates } from './ct/estimateStubs';

const general = { hooksConfig: { route: '/p/SHIP/settings/general' } };
const sprints = { hooksConfig: { route: '/p/SHIP/settings/sprints' } };

test('Estimates_WhenOpenedInPoints_ShouldShowTheTwoChoicesOnGeneral', async ({ mount, page }) => {
  await stubEstimates(page);
  const view = await mount(<EstimateUnitHarness />, general);
  const panel = view.getByTestId(ids.estimatesPanel);

  await expect(panel).toContainText('Story points');
  await expect(panel).toContainText('With velocity, capacity and burndown.');
  await expect(panel).toContainText('Tokens');
  await expect(panel).toContainText(
    'Task estimates add up to Stories, Features and Epics. Sprints have no capacity or velocity.',
  );
  await expect(view.getByTestId(ids.estimatePoints)).toBeChecked();
  await view.getByTestId(ids.tabSprints).click();
  await expect(view.getByTestId(ids.sprintsPanel)).toBeVisible();
  await expect(view.getByTestId(ids.estimatesPanel)).toHaveCount(0);
});

test('Estimates_WhenTokensPicked_ShouldHideVelocityAndSaveItsValuesUnchanged', async ({
  mount,
  page,
}) => {
  const { puts } = await stubEstimates(page);
  const view = await mount(<EstimateUnitHarness />, general);
  await view.getByTestId(ids.estimateTokens).check();
  await view.getByTestId(ids.tabSprints).click();

  await expect(view.getByTestId(ids.velocityHidden)).toHaveText(
    'Velocity settings are hidden while estimates are in tokens.',
  );
  await expect(view.getByTestId(ids.sprintsPanel)).toHaveCount(0);

  await view.getByTestId(ids.save).click();
  await page.getByTestId(ids.unitDialogConfirm).click();
  await expect(view.getByTestId(ids.unsaved)).toHaveCount(0);
  expect(puts.map((p) => p.sprints)).toEqual([
    {
      velocityWindow: 3,
      velocityOverride: 21.5,
      sprintNaming: 'number',
      estimateUnit: 'tokens',
    },
  ]);
});

test('Estimates_WhenSavingToTokens_ShouldAskWithTheCounts', async ({ mount, page }) => {
  const { puts } = await stubEstimates(page);
  const view = await mount(<EstimateUnitHarness />, general);
  await view.getByTestId(ids.estimateTokens).check();
  await view.getByTestId(ids.save).click();

  const dialog = page.getByTestId(componentTestIds.dialog);
  await expect(dialog).toContainText('Estimate this project in tokens?');
  await expect(page.getByTestId(ids.unitDialogTagged)).toHaveText(
    '412 items have a ctx: tag. The tags are removed, and become the estimate of each item that has none.',
  );
  await expect(page.getByTestId(ids.unitDialogPointed)).toHaveText(
    '96 items have story points. They are hidden, not deleted.',
  );
  await expect(dialog).toContainText('Capacity, velocity, burndown and forecast are hidden.');
  await expect(dialog).toContainText(
    'You can switch back to points. The ctx: tags don’t come back.',
  );
  await expect(page.getByTestId(ids.unitDialogCancel)).toHaveText('Cancel');
  await expect(page.getByTestId(ids.unitDialogConfirm)).toHaveText('Switch to tokens');
  expect(puts).toHaveLength(0);
});

test('Estimates_WhenSavingToTokensWithSprintsOff_ShouldNotMentionWhatIsAlreadyHidden', async ({
  mount,
  page,
}) => {
  await stubEstimates(page, { sprintsEnabled: false });
  const view = await mount(<EstimateUnitHarness />, general);
  await view.getByTestId(ids.estimateTokens).check();
  await view.getByTestId(ids.save).click();

  const dialog = page.getByTestId(componentTestIds.dialog);
  await expect(page.getByTestId(ids.unitDialogPointed)).toBeVisible();
  await expect(dialog).toContainText('You can switch back to points.');
  await expect(dialog).not.toContainText(/capacity|velocity|burndown|forecast/i);
});

test('Estimates_WhenOneItemHasATag_ShouldSayItInTheSingularAndLeaveOutTheZero', async ({
  mount,
  page,
}) => {
  await stubEstimates(page, { counts: { taggedTasks: 1, pointedItems: 0 } });
  const view = await mount(<EstimateUnitHarness />, general);
  await view.getByTestId(ids.estimateTokens).check();
  await view.getByTestId(ids.save).click();

  await expect(page.getByTestId(ids.unitDialogTagged)).toHaveText(
    '1 item has a ctx: tag. The tag is removed, and becomes the estimate if the item has none.',
  );
  await expect(page.getByTestId(ids.unitDialogPointed)).toHaveCount(0);
});

test('Estimates_WhenNoItemHasATag_ShouldLeaveTheTagSentencesOut', async ({ mount, page }) => {
  await stubEstimates(page, { counts: { taggedTasks: 0, pointedItems: 1 } });
  const view = await mount(<EstimateUnitHarness />, general);
  await view.getByTestId(ids.estimateTokens).check();
  await view.getByTestId(ids.save).click();

  await expect(page.getByTestId(ids.unitDialogPointed)).toHaveText(
    '1 item has story points. They are hidden, not deleted.',
  );
  await expect(page.getByTestId(ids.unitDialogTagged)).toHaveCount(0);
  await expect(page.getByTestId(componentTestIds.dialog)).not.toContainText('ctx:');
});

test('Estimates_WhenSavingToPoints_ShouldAskAndSwitch', async ({ mount, page }) => {
  const { puts } = await stubEstimates(page, { unit: 'tokens' });
  const view = await mount(<EstimateUnitHarness />, general);
  await view.getByTestId(ids.estimatePoints).check();
  await view.getByTestId(ids.save).click();

  const dialog = page.getByTestId(componentTestIds.dialog);
  await expect(dialog).toContainText('Estimate this project in story points?');
  await expect(dialog).toContainText(
    'Points come back as they were. Token estimates are hidden, not deleted.',
  );
  await expect(page.getByTestId(ids.unitDialogConfirm)).toHaveText('Switch to points');
  await page.getByTestId(ids.unitDialogConfirm).click();

  await expect(view.getByTestId(ids.unsaved)).toHaveCount(0);
  expect(puts.map((p) => p.sprints.estimateUnit)).toEqual(['points']);
});

test('Estimates_WhenCancelled_ShouldKeepTheDraftAndSaveNothing', async ({ mount, page }) => {
  const { puts } = await stubEstimates(page);
  const view = await mount(<EstimateUnitHarness />, general);
  await view.getByTestId(ids.estimateTokens).check();
  await view.getByTestId(ids.save).click();
  await page.getByTestId(ids.unitDialogCancel).click();

  await expect(page.getByTestId(componentTestIds.dialog)).toHaveCount(0);
  await expect(view.getByTestId(ids.estimateTokens)).toBeChecked();
  await expect(view.getByTestId(ids.unsaved)).toContainText('1 unsaved change');
  expect(puts).toHaveLength(0);
});

test('Estimates_WhenTheCountsCannotBeRead_ShouldSaySoAndStillSwitch', async ({ mount, page }) => {
  const { puts } = await stubEstimates(page, { counts: null });
  const view = await mount(<EstimateUnitHarness />, general);
  await view.getByTestId(ids.estimateTokens).check();
  await view.getByTestId(ids.save).click();

  await expect(page.getByTestId(ids.unitDialogCountsFailed)).toHaveText(
    'The number of items affected could not be read. You can still switch.',
  );
  await page.getByTestId(ids.unitDialogConfirm).click();

  await expect(view.getByTestId(ids.unsaved)).toHaveCount(0);
  expect(puts.map((p) => p.sprints.estimateUnit)).toEqual(['tokens']);
});

test('Estimates_WhenSaved_ShouldReadTheProjectsListAgain', async ({ mount, page }) => {
  await stubEstimates(page);
  const view = await mount(<EstimateUnitHarness />, general);
  await expect(view.getByTestId('harness-unit')).toHaveText('points');
  await view.getByTestId(ids.estimateTokens).check();
  await view.getByTestId(ids.save).click();
  await page.getByTestId(ids.unitDialogConfirm).click();

  await expect(view.getByTestId('harness-unit')).toHaveText('tokens');
});

test('Estimates_WhenTheUnitWasNotChanged_ShouldSaveWithoutAskingOrSendingIt', async ({
  mount,
  page,
}) => {
  const { puts } = await stubEstimates(page);
  const view = await mount(<EstimateUnitHarness />, sprints);
  await view.getByTestId(ids.velocityWindow).fill('4');
  await view.getByTestId(ids.save).click();

  await expect(view.getByTestId(ids.unsaved)).toHaveCount(0);
  expect(puts).toHaveLength(1);
  expect(puts[0].sprints).not.toHaveProperty('estimateUnit');
});

test('Estimates_WhileSwitching_ShouldShowSavingAndRefuseASecondSave', async ({ mount, page }) => {
  const { puts, release } = await stubEstimates(page, { hold: true });
  const view = await mount(<EstimateUnitHarness />, general);
  await view.getByTestId(ids.estimateTokens).check();
  await view.getByTestId(ids.save).click();
  await page.getByTestId(ids.unitDialogConfirm).click();

  await expect(view.getByTestId(ids.save)).toHaveText('Saving…');
  await expect(view.getByTestId(ids.save)).toBeDisabled();
  await page.keyboard.press('Control+s');
  await expect(page.getByTestId(componentTestIds.dialog)).toHaveCount(0);
  release();

  await expect(view.getByTestId(ids.unsaved)).toHaveCount(0);
  await expect(view.getByTestId(ids.save)).toHaveText('Save');
  expect(puts).toHaveLength(1);
});

test('Estimates_WhenMember_ShouldShowTheChoiceDisabled', async ({ mount, page }) => {
  await stubEstimates(page, { unit: 'tokens' });
  const view = await mount(<EstimateUnitHarness role="member" />, general);

  await expect(view.getByTestId(ids.estimateTokens)).toBeChecked();
  await expect(view.getByTestId(ids.estimateTokens)).toBeDisabled();
  await expect(view.getByTestId(ids.estimatePoints)).toBeDisabled();
});

test('Estimates_WhileSwitching_ShouldDisableTheDraftSayItIsSavingAndKeepFocus', async ({
  mount,
  page,
}) => {
  const { release } = await stubEstimates(page, { hold: true });
  const view = await mount(<EstimateUnitHarness />, general);
  await view.getByTestId(ids.estimateTokens).check();
  await view.getByTestId(ids.save).click();
  await page.getByTestId(ids.unitDialogConfirm).click();

  await expect(view.getByTestId(ids.estimatePoints)).toBeDisabled();
  await expect(view.getByTestId(ids.generalName)).toBeDisabled();
  await expect(view.getByRole('status')).toHaveText('Saving…');
  await expect(view.getByRole('main')).toBeFocused();
  release();

  await expect(view.getByTestId(ids.estimatePoints)).toBeEnabled();
  await expect(view.getByRole('status')).toHaveText('');
});

test('Estimates_ShouldNameTheChoiceAndAnnounceTheCounts', async ({ mount, page }) => {
  await stubEstimates(page);
  const view = await mount(<EstimateUnitHarness />, general);
  await expect(view.getByRole('radiogroup', { name: 'Estimates' }).getByRole('radio')).toHaveCount(
    2,
  );
  await view.getByTestId(ids.estimateTokens).check();
  await view.getByTestId(ids.save).click();

  await expect(page.locator('[aria-live="polite"]').filter({ hasText: '412 items' })).toBeVisible();
});

test('Save_WhenTheShortcutIsPressedInAField_ShouldGiveTheFocusBack', async ({ mount, page }) => {
  const { release } = await stubEstimates(page, { hold: true });
  const view = await mount(<EstimateUnitHarness />, sprints);
  const naming = view.getByTestId(ids.sprintNaming);
  await naming.selectOption('yearQuarterNumber');
  await naming.focus();
  await page.keyboard.press('Control+s');

  await expect(view.getByRole('main')).toBeFocused();
  release();

  await expect(naming).toBeFocused();
});
