import { expect, test } from '@playwright/experimental-ct-react';
import type { WorkItemDto } from '@shiplean/core/api/workItems';
import { TOKEN_SAMPLES, withTokens } from '../../../components/estimate/ct/tokenSamples';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { touchTestIds } from '../../../touch/testIds';
import { story } from '../ct/fixtures';
import { stubApi } from '../ct/stubApi';
import { WorkItemFormHarness } from '../ct/WorkItemFormHarness';
import { workItemTestIds as ids } from '../testIds';

const item = withTokens(
  { ...story, childPoints: null, sumWarn: false },
  TOKEN_SAMPLES.sumOnly,
) as unknown as WorkItemDto;

test('estimate_takesAWholeRowAndBadTextHoldsTheSaveBar', async ({ mount, page }) => {
  await stubApi(page, item);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, {
    hooksConfig: { route: '/p/SHIP/items/SHIP-141' },
  });
  const strip = await screen.getByTestId(ids.fields).boundingBox();

  for (const field of ['estimateTokens', 'sprint']) {
    const cell = await screen.locator(`[data-field="${field}"]`).boundingBox();
    expect(cell!.width).toBeCloseTo(strip!.width, 0);
  }

  await screen.getByTestId(estimateTestIds.fieldInput).fill('lots');

  const bar = page.getByTestId(touchTestIds.saveBar);
  await expect(bar.getByTestId(touchTestIds.saveBarMessage)).toHaveText('Estimate');
  await expect(bar.getByTestId(touchTestIds.saveBarSave)).toBeDisabled();
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(390);

  await bar.getByTestId(touchTestIds.saveBarDiscard).tap();

  await expect(screen.getByTestId(estimateTestIds.fieldInput)).toHaveValue('');
  await expect(bar).toHaveCount(0);
});
