import { expect, test } from '@playwright/experimental-ct-react';
import { TOKEN_SAMPLES, withTokens } from '../../../components/estimate/ct/tokenSamples';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { touchTestIds } from '../../../touch/testIds';
import { backlogView, itemRow, PROJECT, treeRows, treeView } from '../ct/fixtures';
import { stubBacklog } from '../ct/stubApi';
import { ListMode } from '../list/ListMode';
import { backlogTestIds as ids } from '../testIds';
import { TreeMode } from '../tree/TreeMode';

// The Stories list and Tree on a phone, in a project that estimates in tokens.

const route = { hooksConfig: { route: '/p/SHIP/backlogs/stories' } };

test('TouchRow_WhenInTokens_ShouldShowTheEstimateWherePointsAre', async ({ mount, page }) => {
  await stubBacklog(
    page,
    backlogView([
      withTokens(itemRow({ key: 'SHIP-1', rank: 1 }), TOKEN_SAMPLES.ownAndSum),
      withTokens(itemRow({ key: 'SHIP-2', rank: 2 }), TOKEN_SAMPLES.sumOnly),
    ]),
  );
  await mount(<ListMode project={PROJECT} />, route);

  const points = page.getByTestId(ids.row).getByTestId(ids.points);
  await expect(points.nth(0)).toHaveText('600kΣ750k');
  await expect(points.nth(1)).toHaveText('Σ590k+1?');
});

test('MoreSheet_WhenSortedByTheEstimate_ShouldSayEstimate', async ({ mount, page }) => {
  await stubBacklog(page, backlogView([withTokens(itemRow({ key: 'SHIP-1' }), TOKEN_SAMPLES.own)]));
  const project = { ...PROJECT, estimateUnit: 'tokens' };
  await page.route('**/api/projects', (r) => r.fulfill({ json: [project] }));
  await page.route('**/api/projects/p1/usage/backlog-sort', (r) => r.fulfill({ status: 204 }));
  // A phone has no column headings: the sort is made wide, then carried down.
  await page.setViewportSize({ width: 1280, height: 800 });
  await mount(<ListMode project={PROJECT} />, route);
  await page
    .locator(`[data-testid="${ids.columnHeader}"][data-column="points"]`)
    .getByTestId(ids.columnSort)
    .click();
  await page.setViewportSize({ width: 390, height: 800 });

  await page.getByTestId(ids.toolbarRow).getByTestId(touchTestIds.moreButton).tap();

  await expect(page.getByTestId(ids.moreSort)).toContainText('Sorted by Estimate, ascending');
});

test('TreeGroupHeader_WhenTokens_ShouldDrawTheEstimateMark', async ({ mount, page }) => {
  const { rows, mobile } = treeRows();
  await stubBacklog(
    page,
    treeView(
      rows.map((r) =>
        withTokens(r, r.id === mobile.id ? TOKEN_SAMPLES.none : TOKEN_SAMPLES.sumOnly),
      ),
    ),
  );
  const project = { ...PROJECT, estimateUnit: 'tokens' };
  await page.route('**/api/projects', (r) => r.fulfill({ json: [project] }));
  await mount(<TreeMode project={PROJECT} />, {
    hooksConfig: { route: '/p/SHIP/backlogs/stories?mode=tree' },
  });
  const rollup = (key: string) =>
    page.locator(`[data-testid="${ids.treeGroup}"][data-key="${key}"]`).getByTestId(ids.treeRollup);

  await expect(rollup('SHIP-101')).toContainText('3 items · ');
  await expect(rollup('SHIP-101').getByTestId(estimateTestIds.sum)).toHaveText('Σ590k');
  await expect(rollup('SHIP-101').getByTestId(estimateTestIds.missing)).toHaveText('+1?');
  await expect(rollup('SHIP-102').getByTestId(estimateTestIds.none)).toHaveText('?');
});
