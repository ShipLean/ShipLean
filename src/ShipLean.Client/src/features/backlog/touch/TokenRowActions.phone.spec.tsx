import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { TOKEN_SAMPLES, withTokens } from '../../../components/estimate/ct/tokenSamples';
import { touchTestIds } from '../../../touch/testIds';
import { backlogView, itemRow, PROJECT, review } from '../ct/fixtures';
import { RowActionsHarness } from '../ct/RowActionsHarness';
import { stubBacklog } from '../ct/stubApi';
import { ListMode } from '../list/ListMode';
import { backlogTestIds as ids } from '../testIds';

// The row ⋯ and the estimate sheet on a phone, in a project that estimates in tokens.

const route = { hooksConfig: { route: '/p/SHIP/backlogs/stories' } };
const ROWS = [
  withTokens(itemRow({ key: 'SHIP-1', rank: 1 }), { ...TOKEN_SAMPLES.own, own: 123_456 }),
  withTokens(itemRow({ key: 'SHIP-2', rank: 2 }), TOKEN_SAMPLES.none),
  withTokens(itemRow({ key: 'SHIP-3', rank: 3 }), TOKEN_SAMPLES.sumOnly),
  withTokens(itemRow({ key: 'SHIP-4', rank: 4 }), TOKEN_SAMPLES.own),
];
const rowOf = (page: Page, key: string) =>
  page.getByTestId(ids.row).and(page.locator(`[data-key="${key}"]`));
const openMore = async (page: Page, key: string) => {
  await rowOf(page, key).getByTestId(touchTestIds.moreButton).tap();
  await page
    .locator(`[data-testid="${touchTestIds.actionSheetRow}"][data-action-id="points"]`)
    .tap();
  await expect(page.getByTestId(ids.pointsSheet)).toBeVisible();
};

async function open(
  mount: (node: React.JSX.Element, options?: object) => Promise<unknown>,
  page: Page,
) {
  const server = await stubBacklog(page, backlogView(ROWS));
  await mount(<RowActionsHarness project={PROJECT} />, route);
  await expect(page.getByTestId(ids.row)).toHaveCount(4);
  return server;
}

test('EstimateSheet_WhenValueSaved_ShouldSendTokens', async ({ mount, page }) => {
  const server = await open(mount, page);
  await openMore(page, 'SHIP-2');
  await expect(page.getByTestId(ids.pointsScale)).toHaveCount(0);

  await page.getByTestId(ids.pointsSheetInput).fill('60k');
  await page.getByTestId(ids.pointsSheetSave).tap();

  await expect.poll(() => server.patches.length).toBe(1);
  expect(server.patches[0].body).toMatchObject({
    changes: { estimateTokens: { value: 60_000 }, points: null },
  });
  await expect(page.getByTestId(ids.pointsSheet)).toBeHidden();
});

test('EstimateSheet_WhenCleared_ShouldSendNull', async ({ mount, page }) => {
  const server = await open(mount, page);
  await openMore(page, 'SHIP-1');
  // The saved number is offered whole, so saving it unchanged can't round it.
  await expect(page.getByTestId(ids.pointsSheetInput)).toHaveValue('123456');
  await expect(page.getByTestId(ids.pointsSheetClear)).toBeInViewport({ ratio: 1 });

  await page.getByTestId(ids.pointsSheetClear).tap();

  await expect.poll(() => server.patches.length).toBe(1);
  expect(server.patches[0].body).toMatchObject({ changes: { estimateTokens: { value: null } } });
});

test('EstimateQueue_WhenOpened_ShouldFitThePhone', async ({ mount, page }) => {
  await stubBacklog(page, { ...backlogView(ROWS), review: review({ unestimated: ['id-SHIP-2'] }) });
  await mount(<ListMode project={PROJECT} />, route);

  await page.getByTestId(ids.notEstimatedEstimate).tap();

  await expect(page.getByTestId(ids.pointsSheetClear)).toBeInViewport({ ratio: 1 });
});

test('EstimateSheet_WhenInvalid_ShouldStayOpenAndSendNothing', async ({ mount, page }) => {
  const server = await open(mount, page);
  await openMore(page, 'SHIP-2');

  await page.getByTestId(ids.pointsSheetInput).fill('1,5k');
  await page.getByTestId(ids.pointsSheetSave).tap();

  await expect(page.getByTestId(ids.pointsSheetInput)).toHaveAttribute('aria-invalid', 'true');
  await expect(page.getByTestId(ids.pointsSheetInput)).toHaveValue('1,5k');
  expect(server.patches).toHaveLength(0);
});

for (const [name, key] of [
  ['SumOnly', 'SHIP-3'],
  ['Own', 'SHIP-4'],
]) {
  test(`TouchRowEstimate_When${name}Tapped_ShouldOpenTheSheet`, async ({ mount, page }) => {
    await open(mount, page);
    const mark = rowOf(page, key).getByTestId(ids.points);
    const box = (await mark.boundingBox())!;
    expect(box.width).toBeGreaterThanOrEqual(32);
    expect(box.height).toBeGreaterThanOrEqual(32);

    await mark.tap();

    await expect(page.getByTestId(ids.pointsSheet)).toBeVisible();
  });
}

test('EstimateSheet_WhenSavedFromTheChip_ShouldKeepFocusOnTheRowsEstimate', async ({
  mount,
  page,
}) => {
  await open(mount, page);
  const chip = rowOf(page, 'SHIP-2').getByTestId(ids.points);
  await chip.focus();
  await page.keyboard.press('Enter');
  await page.getByTestId(ids.pointsSheetInput).fill('60k');

  await page.getByTestId(ids.pointsSheetInput).press('Enter');

  await expect(page.getByTestId(ids.pointsSheet)).toBeHidden();
  await expect(chip).toBeFocused();
});
