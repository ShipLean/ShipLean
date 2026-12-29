import { expect, test } from '@playwright/experimental-ct-react';
import { TOKEN_SAMPLES, withTokens } from '../../../components/estimate/ct/tokenSamples';
import { backlogView, itemRow, PROJECT } from '../ct/fixtures';
import { touchTestIds } from '../../../touch/testIds';
import { SelectModeHarness } from '../ct/SelectModeHarness';
import { stubBacklog } from '../ct/stubApi';
import { ListMode } from '../list/ListMode';
import { backlogTestIds as ids } from '../testIds';

// The bulk bar's estimate sheet on a phone, in a project that estimates in tokens.

test('BulkEstimateSheet_WhenValueSet_ShouldSendTokensForEveryRow', async ({ mount, page }) => {
  const rows = ['SHIP-1', 'SHIP-2'].map((key, index) =>
    withTokens(itemRow({ key, rank: index + 1 }), TOKEN_SAMPLES.own),
  );
  const server = await stubBacklog(page, backlogView(rows));
  const project = { ...PROJECT, estimateUnit: 'tokens' };
  await page.route('**/api/projects', (r) => r.fulfill({ json: [project] }));
  await mount(
    <SelectModeHarness>
      <ListMode project={PROJECT} />
    </SelectModeHarness>,
    { hooksConfig: { route: '/p/SHIP/backlogs/stories' } },
  );
  await page.getByTestId(touchTestIds.moreButton).first().tap();
  await page
    .locator(`[data-testid="${touchTestIds.actionSheetRow}"][data-action-id="select"]`)
    .tap();
  for (const row of rows)
    await page
      .locator(`[data-testid="${ids.row}"][data-key="${row.key}"]`)
      .getByTestId(ids.touchRowSelect)
      .tap();
  await expect(page.getByTestId(ids.bulkBar)).not.toContainText('pts');
  await expect(page.getByTestId(ids.bulkTouchPoints)).toHaveText('Estimate');
  await page.getByTestId(ids.bulkTouchPoints).tap();

  await page.getByTestId(ids.bulkSheetPointsInput).fill('soon');
  await page.getByTestId(ids.bulkSheetPointsSet).tap();
  await expect(page.getByTestId(ids.bulkSheetPointsInput)).toHaveAttribute('aria-invalid', 'true');
  expect(server.bulks).toHaveLength(0);

  await page.getByTestId(ids.bulkSheetPointsInput).fill('90k');
  await page.getByTestId(ids.bulkSheetPointsSet).tap();

  await expect.poll(() => server.bulks.length).toBe(1);
  expect(server.bulks[0].items.map((i) => i.changes?.estimateTokens)).toEqual([
    { value: 90_000 },
    { value: 90_000 },
  ]);
});
