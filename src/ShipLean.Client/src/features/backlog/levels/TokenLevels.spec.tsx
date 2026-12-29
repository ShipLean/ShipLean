import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import type { BacklogRowDto } from '@shiplean/core/api/views';
import { TOKEN_SAMPLES, withTokens } from '../../../components/estimate/ct/tokenSamples';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { EPIC_ROWS, FEATURE_ROWS, FEATURE_TREE_ROWS, levelView } from '../ct/levelFixtures';
import { LevelSlotHarness } from '../ct/LevelSlotHarness';
import { PROJECT } from '../ct/fixtures';
import { stubLevel } from '../ct/stubLevels';
import { backlogTestIds as ids } from '../testIds';

// The Features and Epics backlogs in a project that estimates in tokens.

const at = (route: string) => ({ hooksConfig: { route } });
const samples = [
  TOKEN_SAMPLES.own,
  { ...TOKEN_SAMPLES.ownAndSum, sumOver: true },
  TOKEN_SAMPLES.sumOnly,
  TOKEN_SAMPLES.none,
];
const rowsOf = (base: BacklogRowDto) =>
  samples.map((tokens, i) =>
    withTokens({ ...base, id: `id-${i}`, key: `SHIP-${i + 1}`, rank: i + 1 }, tokens),
  );
const inTokens = (page: Page) =>
  page.route('**/api/projects', (r) =>
    r.fulfill({ json: [{ ...PROJECT, estimateUnit: 'tokens' }] }),
  );
const heading = (page: Page) =>
  page.locator(`[data-testid="${ids.columnHeader}"][data-column="points"]`);
const mark = (page: Page, key: string) =>
  page.locator(`[data-testid="${ids.row}"][data-key="${key}"]`).getByTestId(estimateTestIds.mark);

for (const { level, base } of [
  { level: 'features', base: FEATURE_ROWS[0] },
  { level: 'epics', base: EPIC_ROWS[0] },
] as const) {
  test(`Levels_WhenTokens_ShouldDrawEachEstimateStateOn_${level}`, async ({ mount, page }) => {
    await stubLevel(page, levelView(level, rowsOf(base)));
    await inTokens(page);
    await mount(<LevelSlotHarness project={PROJECT} />, at(`/p/SHIP/backlogs/${level}`));

    await expect(mark(page, 'SHIP-1')).toHaveText('600k');
    await expect(mark(page, 'SHIP-2')).toHaveText('600kΣ750k');
    const sum = mark(page, 'SHIP-2').getByTestId(estimateTestIds.sum);
    await expect(sum).toHaveClass(/text-caution/);
    await expect(mark(page, 'SHIP-3')).toHaveText('Σ590k+1?');
    await expect(mark(page, 'SHIP-4')).toHaveText('?');
    await expect(heading(page)).toHaveText('Estimate');
    await page.getByTestId(ids.columnsButton).click();
    await expect(page.getByTestId(ids.columnsMenu)).toContainText('Estimate');
    await expect(page.getByTestId(ids.columnsMenu)).not.toContainText('Pts');
  });
}

test('FeaturesTree_WhenTokens_ShouldShowTheNoParentSumAndSayEstimate', async ({ mount, page }) => {
  const rows = FEATURE_TREE_ROWS.map((row) => withTokens(row, TOKEN_SAMPLES.sumOnly));
  await stubLevel(page, levelView('features', rows, 'tree'));
  await inTokens(page);
  await mount(<LevelSlotHarness project={PROJECT} />, at('/p/SHIP/backlogs/features?mode=tree'));

  const noParent = page.locator(`[data-testid="${ids.treeGroup}"][data-kind="noParentGroup"]`);
  await expect(noParent.getByTestId(ids.treeRollup)).toHaveText('1 Feature · Σ590k+1?');
  await expect(heading(page)).toHaveText('Estimate');
  await expect(mark(page, 'SHIP-104')).toHaveText('Σ590k+1?');
});
