import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { componentTestIds } from '../../../components/testIds';
import { TOKEN_SAMPLES, withTokens } from '../../../components/estimate/ct/tokenSamples';
import { touchTestIds } from '../../../touch/testIds';
import { backlogView, itemRow, planningSprints, PROJECT } from '../ct/fixtures';
import { RowActionsHarness } from '../ct/RowActionsHarness';
import { SelectModeHarness } from '../ct/SelectModeHarness';
import { stubBacklog } from '../ct/stubApi';
import { ListMode } from '../list/ListMode';
import { backlogTestIds as ids } from '../testIds';

// The "Move to sprint" sheets on a phone, for one row and for many, in a project that estimates in tokens.

const route = { hooksConfig: { route: '/p/SHIP/backlogs/stories' } };
const own = (key: string, value: number) =>
  withTokens(itemRow({ key }), { ...TOKEN_SAMPLES.own, own: value, left: value });
const ROWS = [
  own('SHIP-1', 120_000),
  own('SHIP-2', 60_000),
  withTokens(itemRow({ key: 'SHIP-3' }), TOKEN_SAMPLES.none),
];

async function stub(page: Page) {
  const capacity: string[] = [];
  page.on('request', (request) => {
    if (/\/api\/.*(capacity|velocity)/i.test(request.url())) capacity.push(request.url());
  });
  await stubBacklog(page, backlogView(ROWS), { sprints: planningSprints() });
  const project = { ...PROJECT, estimateUnit: 'tokens' };
  await page.route('**/api/projects', (r) => r.fulfill({ json: [project] }));
  return capacity;
}

const sheet = (page: Page) => page.getByTestId(touchTestIds.sheet);

async function expectNoCapacity(page: Page) {
  await expect(sheet(page)).not.toContainText(/pts|over|\//);
  await expect(sheet(page).getByTestId(componentTestIds.capacityBar)).toHaveCount(0);
}

for (const [key, moved] of [
  ['SHIP-1', '1 item · 120k'],
  ['SHIP-3', '1 item · ?'],
]) {
  test(`TokenRowSprintSheet_For${key}_ShouldShowWhatMoves`, async ({ mount, page }) => {
    const capacity = await stub(page);
    await mount(<RowActionsHarness project={PROJECT} />, route);

    await page
      .locator(`[data-testid="${ids.row}"][data-key="${key}"]`)
      .getByTestId(touchTestIds.moreButton)
      .tap();
    await page
      .locator(`[data-testid="${touchTestIds.actionSheetRow}"][data-action-id="sprint"]`)
      .tap();

    await expect(page.getByTestId(ids.rowSprintOption)).toHaveCount(4);
    // Said once, under the title: no sprint repeats it or shows a sum.
    await expect(page.getByTestId(ids.rowSprintOption).filter({ hasText: /item|=/ })).toHaveCount(
      0,
    );
    await expect(sheet(page)).toContainText(moved);
    await expectNoCapacity(page);
    expect(capacity).toEqual([]);
  });
}

test('TokenBulkSprintSheet_ShouldShowWhatMoves', async ({ mount, page }) => {
  const capacity = await stub(page);
  await mount(
    <SelectModeHarness>
      <ListMode project={PROJECT} />
    </SelectModeHarness>,
    route,
  );
  await page.getByTestId(touchTestIds.moreButton).first().tap();
  await page
    .locator(`[data-testid="${touchTestIds.actionSheetRow}"][data-action-id="select"]`)
    .tap();
  for (const row of ROWS)
    await page
      .locator(`[data-testid="${ids.row}"][data-key="${row.key}"]`)
      .getByTestId(ids.touchRowSelect)
      .tap();

  await page.getByTestId(ids.bulkTouchSprint).tap();

  await expect(page.getByTestId(ids.bulkMoveSprint).first()).toBeVisible();
  await expect(page.getByTestId(ids.bulkSum)).toHaveCount(0);
  await expect(sheet(page)).toContainText('3 items · 180k +1?');
  await expect(sheet(page)).toContainText('SHIP-3 has no estimate, so it adds 0.');
  await expectNoCapacity(page);
  expect(capacity).toEqual([]);
});
