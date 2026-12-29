import { expect, test } from '@playwright/experimental-ct-react';
import { componentTestIds } from '../../../components/testIds';
import { touchTestIds } from '../../../touch/testIds';
import { settingsTestIds as ids } from '../testIds';
import { EstimateUnitHarness } from './ct/EstimateUnitHarness';
import { stubEstimates } from './ct/estimateStubs';

const route = (path: string) => ({ hooksConfig: { route: `/p/SHIP/settings${path}` } });

test('Index_WhenTheProjectEstimatesInTokens_ShouldSaySprintLengthAndEstimates', async ({
  mount,
  page,
}) => {
  await stubEstimates(page, { unit: 'tokens' });
  const view = await mount(<EstimateUnitHarness />, route(''));

  await expect(view.getByTestId(ids.settingsIndexRow).filter({ hasText: 'Sprint' })).toContainText(
    'Sprint length and estimates',
  );
});

test('Index_WhenTheProjectEstimatesInPoints_ShouldStillNameTheVelocitySettings', async ({
  mount,
  page,
}) => {
  await stubEstimates(page);
  const view = await mount(<EstimateUnitHarness />, route(''));

  await expect(view.getByTestId(ids.settingsIndexRow).filter({ hasText: 'Sprint' })).toContainText(
    'Sprint length, velocity window and override',
  );
});

test('Estimates_WhenSwitchedOnAPhone_ShouldAskFullScreenAndSave', async ({ mount, page }) => {
  const { puts } = await stubEstimates(page);
  const view = await mount(<EstimateUnitHarness />, route('/sprints'));
  await view.getByTestId(ids.estimateTokens).check();
  await expect(view.getByTestId(ids.velocityHidden)).toBeVisible();
  await view.getByTestId(touchTestIds.saveBarSave).click();

  const dialog = page.getByTestId(componentTestIds.dialog);
  await expect(dialog).toContainText('Estimate this project in tokens?');
  expect((await dialog.boundingBox())!.width).toBe(390);
  await page.getByTestId(ids.unitDialogConfirm).click();

  await expect(view.getByTestId('harness-unit')).toHaveText('tokens');
  expect(puts).toHaveLength(1);
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(390);
});

test('Estimates_WhileSwitchingOnAPhone_ShouldDisableTheChoiceAndDiscard', async ({
  mount,
  page,
}) => {
  const { release } = await stubEstimates(page, { hold: true });
  const view = await mount(<EstimateUnitHarness />, route('/sprints'));
  await view.getByTestId(ids.estimateTokens).check();
  await view.getByTestId(touchTestIds.saveBarSave).click();
  await page.getByTestId(ids.unitDialogConfirm).click();

  await expect(view.getByTestId(touchTestIds.saveBarDiscard)).toBeDisabled();
  await expect(view.getByTestId(ids.estimatePoints)).toBeDisabled();
  release();

  await expect(view.getByTestId('harness-unit')).toHaveText('tokens');
});
