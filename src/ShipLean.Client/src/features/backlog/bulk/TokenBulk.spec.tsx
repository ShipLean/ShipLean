import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { TOKEN_SAMPLES, withTokens } from '../../../components/estimate/ct/tokenSamples';
import { ToastHost } from '../../../components/ToastHost';
import { backlogView, itemRow, PROJECT } from '../ct/fixtures';
import { stubBacklog } from '../ct/stubApi';
import { ListMode } from '../list/ListMode';
import { backlogTestIds as ids } from '../testIds';

// Setting the estimate of many rows in a project that estimates in tokens.

const route = { hooksConfig: { route: '/p/SHIP/backlogs/stories' } };
const own = (value: number) => ({ ...TOKEN_SAMPLES.own, own: value, left: value });
const ROWS = [own(60_000), TOKEN_SAMPLES.none, own(45_000)].map((tokens, index) =>
  withTokens(itemRow({ key: `SHIP-${index + 1}`, rank: index + 1 }), tokens),
);

async function open(
  mount: (node: React.JSX.Element, options?: object) => Promise<unknown>,
  page: Page,
) {
  const server = await stubBacklog(page, backlogView(ROWS));
  const project = { ...PROJECT, estimateUnit: 'tokens' };
  await page.route('**/api/projects', (r) => r.fulfill({ json: [project] }));
  await mount(
    <>
      <ListMode project={PROJECT} />
      <ToastHost />
    </>,
    route,
  );
  for (const row of ROWS)
    await page
      .locator(`[data-testid="${ids.row}"][data-key="${row.key}"]`)
      .getByRole('checkbox')
      .click();
  await page.getByTestId(ids.bulkSetPoints).click();
  await expect(page.getByTestId(ids.bulkPointsInput)).toHaveAccessibleName('Set estimate');
  return server;
}

test('BulkEstimate_WhenSetThenUndone_ShouldPutBackEachRowsOwn', async ({ mount, page }) => {
  const server = await open(mount, page);
  await expect(page.getByTestId(ids.bulkBar)).not.toContainText('pts');

  await page.getByTestId(ids.bulkPointsInput).fill('90k');
  await page.getByTestId(ids.bulkPointsInput).press('Enter');

  await expect.poll(() => server.bulks.length).toBe(1);
  expect(server.bulks[0].items.map((i) => i.changes?.estimateTokens)).toEqual(
    Array(3).fill({ value: 90_000 }),
  );
  expect(server.bulks[0].items.map((i) => i.changes?.points)).toEqual([null, null, null]);

  await page.getByTestId(ids.undo).click();

  await expect.poll(() => server.bulks.length).toBe(2);
  expect(server.bulks[1].items.map((i) => i.changes?.estimateTokens)).toEqual([
    { value: 60_000 },
    { value: null },
    { value: 45_000 },
  ]);
});

test('BulkEstimate_WhenInvalid_ShouldKeepTheTextAndSendNothing', async ({ mount, page }) => {
  const server = await open(mount, page);

  await page.getByTestId(ids.bulkPointsInput).fill('soon');
  await page.getByTestId(ids.bulkPointsInput).press('Enter');

  await expect(page.getByTestId(ids.bulkPointsInput)).toHaveAttribute('aria-invalid', 'true');
  await expect(page.getByTestId(ids.bulkPointsInput)).toHaveValue('soon');
  expect(server.bulks).toHaveLength(0);
});
