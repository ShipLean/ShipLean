import { expect, test } from '@playwright/experimental-ct-react';
import { TOKEN_SAMPLES, withTokens } from '../../../components/estimate/ct/tokenSamples';
import { touchTestIds } from '../../../touch/testIds';
import { backlogView, itemRow, PROJECT } from '../ct/fixtures';
import { stubBacklog } from '../ct/stubApi';
import { ListMode } from '../list/ListMode';
import { backlogTestIds as ids } from '../testIds';

// The Stories list on a phone, in a project that estimates in tokens.

const route = { hooksConfig: { route: '/p/SHIP/backlogs/stories' } };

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
