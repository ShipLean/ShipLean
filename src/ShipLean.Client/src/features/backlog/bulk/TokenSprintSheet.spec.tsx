import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { componentTestIds } from '../../../components/testIds';
import { TOKEN_SAMPLES, withTokens } from '../../../components/estimate/ct/tokenSamples';
import { backlogView, itemRow, planningSprints, PROJECT } from '../ct/fixtures';
import { stubBacklog } from '../ct/stubApi';
import { ListMode } from '../list/ListMode';
import { backlogTestIds as ids } from '../testIds';

// Moving many rows to a sprint in a project that estimates in tokens: what moves, and no capacity.

const route = { hooksConfig: { route: '/p/SHIP/backlogs/stories' } };
const own = (key: string, value: number) =>
  withTokens(itemRow({ key }), { ...TOKEN_SAMPLES.own, own: value, left: value });
const ROWS = [own('SHIP-1', 120_000), own('SHIP-2', 45_000), own('SHIP-3', 15_000)];

async function selectAll(
  mount: (node: React.JSX.Element, options?: object) => Promise<unknown>,
  page: Page,
) {
  const capacity: string[] = [];
  page.on('request', (request) => {
    if (/\/api\/.*(capacity|velocity)/i.test(request.url())) capacity.push(request.url());
  });
  await stubBacklog(page, backlogView(ROWS), { sprints: planningSprints() });
  const project = { ...PROJECT, estimateUnit: 'tokens' };
  await page.route('**/api/projects', (r) => r.fulfill({ json: [project] }));
  await mount(<ListMode project={PROJECT} />, route);
  for (const row of ROWS)
    await page
      .locator(`[data-testid="${ids.row}"][data-key="${row.key}"]`)
      .getByRole('checkbox')
      .click();
  return capacity;
}

test('TokenSprintButtons_ShouldShowWhatMoves_AndAskForNoCapacity', async ({ mount, page }) => {
  const capacity = await selectAll(mount, page);

  const sums = page.getByTestId(ids.bulkBar).getByTestId(ids.bulkSum);
  await expect(sums.first()).toHaveText('3 items · 180k');
  for (const sum of await sums.all()) await expect(sum).toHaveText('3 items · 180k');
  await expect(page.getByTestId(ids.bulkBar)).not.toContainText(/pts|over|\//);
  await expect(page.getByTestId(ids.bulkBar).getByTestId(componentTestIds.capacityBar)).toHaveCount(
    0,
  );
  expect(capacity).toEqual([]);
});
