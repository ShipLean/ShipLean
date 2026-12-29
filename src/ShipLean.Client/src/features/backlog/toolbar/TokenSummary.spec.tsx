import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { TOKEN_SAMPLES, withTokens } from '../../../components/estimate/ct/tokenSamples';
import { backlogView, itemRow, PROJECT } from '../ct/fixtures';
import { stubBacklog } from '../ct/stubApi';
import { ListMode } from '../list/ListMode';
import { backlogTestIds as ids } from '../testIds';

// The summary line and the Columns menu of the Stories backlog in a project that estimates in tokens.

const route = { hooksConfig: { route: '/p/SHIP/backlogs/stories' } };
const left = (key: string, tokens: number) =>
  withTokens(itemRow({ key }), { ...TOKEN_SAMPLES.own, own: tokens, left: tokens });
const STORY = left('SHIP-1', 200_000);
const BUG = {
  ...left('SHIP-2', 30_000),
  parent: { id: STORY.id, key: STORY.key, type: STORY.type!, title: STORY.title },
};
const ROWS = [STORY, BUG, left('SHIP-3', 105_000)];

async function open(
  mount: (node: React.JSX.Element, options?: object) => Promise<unknown>,
  page: Page,
  rows = ROWS,
) {
  await stubBacklog(page, backlogView(rows));
  const project = { ...PROJECT, estimateUnit: 'tokens' };
  await page.route('**/api/projects', (r) => r.fulfill({ json: [project] }));
  await mount(<ListMode project={PROJECT} />, route);
}

for (const width of [390, 320]) {
  test(`TokenSummary_At${width}_ShouldSayTheTokensLeftOfTheRowsShown`, async ({ mount, page }) => {
    await page.setViewportSize({ width, height: 800 });
    await open(mount, page);

    const summary = page.getByTestId(ids.summary);
    await expect(summary).toContainText('3 items');
    await expect(summary).toContainText('305k tokens left');
    await expect(summary).not.toContainText('pts');
  });
}

test('TokenColumnsMenu_ShouldCallTheColumnEstimate', async ({ mount, page }) => {
  await open(mount, page);

  await page.getByTestId(ids.columnsButton).click();

  const option = page.locator(`[data-testid="${ids.columnsMenu}"] label`, {
    has: page.locator('[data-column="points"]'),
  });
  await expect(option).toHaveText('Estimate');
});
