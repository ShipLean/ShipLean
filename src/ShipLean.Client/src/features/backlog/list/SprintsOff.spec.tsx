import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { stubSprintsOff } from '../../shell/shellFixtures';
import { BacklogPageHarness } from '../ct/BacklogPageHarness';
import { backlogView, EMPTY_PROJECT, itemRow, planningView, PROJECT, ROWS } from '../ct/fixtures';
import { stubBacklog } from '../ct/stubApi';
import { backlogTestIds as ids } from '../testIds';
import { ListMode } from './ListMode';

const route = { hooksConfig: { route: '/p/SHIP/backlogs/stories' } };
const planning = { hooksConfig: { route: '/p/SHIP/backlogs/stories?mode=planning' } };
const headers = (page: Page) =>
  page
    .getByTestId(ids.columnHeader)
    .evaluateAll((els) => els.map((e) => e.getAttribute('data-column')));
const modes = (page: Page) =>
  page
    .getByTestId(ids.modeOption)
    .evaluateAll((els) => els.map((e) => e.getAttribute('data-mode')));

// The last row is in a future sprint that was planned before sprints were turned off.
const PLACE_ROWS = [
  itemRow({ key: 'SHIP-1', rank: 1 }),
  itemRow({ key: 'SHIP-2', rank: 2, sprint: { id: 'sp25', name: 'Sprint 25', status: 'future' } }),
  itemRow({ key: 'SHIP-3', rank: 3, sprint: { id: 'sp25', name: 'Sprint 25', status: 'future' } }),
];

async function paste(page: Page, text: string) {
  await page.getByTestId(ids.addTitle).evaluate((input, value) => {
    const data = new DataTransfer();
    data.setData('text', value);
    input.dispatchEvent(
      new ClipboardEvent('paste', { clipboardData: data, bubbles: true, cancelable: true }),
    );
  }, text);
}

const focusRow = (page: Page, key: string) =>
  page.getByTestId(ids.row).filter({ hasText: key }).getByTestId(ids.rowSelect).click();

test('Backlog_WhenSprintsOff_ShouldOfferNoPlanningMode', async ({ mount, page }) => {
  await stubBacklog(page, backlogView(ROWS));
  await stubSprintsOff(page);
  await mount(<BacklogPageHarness project={PROJECT} />, planning);

  await expect(page.getByTestId('harness-address')).toHaveText('/p/SHIP/backlogs/stories');
  await expect(page.getByTestId(ids.row)).toHaveCount(2);
  expect(await modes(page)).toEqual(['list', 'tree']);
});

test('Backlog_WhenSprintsOn_ShouldKeepPlanningMode', async ({ mount, page }) => {
  await stubBacklog(page, planningView());
  await mount(<BacklogPageHarness project={PROJECT} />, planning);

  await expect(page.getByTestId(ids.row).first()).toBeVisible();
  await expect(page.getByTestId('harness-address')).toHaveText(
    '/p/SHIP/backlogs/stories?mode=planning',
  );
  expect(await modes(page)).toEqual(['list', 'planning', 'tree']);
});

test('Backlog_WhenSprintsOff_ShouldShowNoPullLineOrSprintChip', async ({ mount, page }) => {
  await stubBacklog(page, backlogView(ROWS));
  await stubSprintsOff(page);
  await mount(<BacklogPageHarness project={PROJECT} />, planning);

  await expect(page.getByTestId(ids.row)).toHaveCount(2);
  // The column goes, so the sprint chips the same rows show with sprints on have nowhere to be.
  await expect.poll(() => headers(page)).not.toContain('sprint');
  await expect(page.getByTestId(ids.sprintChip)).toHaveCount(0);
  await expect(page.getByTestId(ids.pullLine)).toHaveCount(0);
  await expect(page.getByTestId(ids.planningSection)).toHaveCount(0);
});

test('Columns_WhenSprintsOff_ShouldOfferNoSprintAndKeepItsSavedChoice', async ({ mount, page }) => {
  const server = await stubBacklog(page, backlogView(ROWS), {
    saved: { hiddenColumns: { stories: ['sprint'] } },
  });
  await stubSprintsOff(page);
  // stubSprintsOff answers only the recent projects preference; the backlog's own is stubbed above.
  await mount(<ListMode project={PROJECT} />, route);
  await expect(page.getByTestId(ids.row)).toHaveCount(2);

  await page.getByTestId(ids.columnsButton).click();
  await expect(
    page.locator(`[data-testid="${ids.columnOption}"][data-column="tags"]`),
  ).toBeVisible();
  await expect(
    page.locator(`[data-testid="${ids.columnOption}"][data-column="sprint"]`),
  ).toHaveCount(0);

  // click, not uncheck: the box follows the preference cache, which tells React a tick after the click.
  await page.locator(`[data-testid="${ids.columnOption}"][data-column="tags"]`).click();
  await expect.poll(() => server.puts.length).toBe(1);
  expect(server.puts[0]).toEqual({ hiddenColumns: { stories: ['sprint', 'tags'] } });
});

test('EmptyBacklog_WhenSprintsOff_ShouldOfferNoSprint', async ({ mount, page }) => {
  await stubBacklog(page, backlogView([]));
  await stubSprintsOff(page);
  await mount(<ListMode project={EMPTY_PROJECT} />, route);

  await expect(page.getByTestId(ids.emptyCreate)).toBeVisible();
  await expect(page.getByTestId(ids.emptySprint)).toHaveCount(0);
});

test('Paste_WhenSprintsOff_ShouldOfferNoSprintAndSendNone', async ({ mount, page }) => {
  const server = await stubBacklog(page, backlogView(PLACE_ROWS));
  await stubSprintsOff(page);
  await mount(<ListMode project={PROJECT} />, route);
  await expect.poll(() => headers(page)).not.toContain('sprint');
  await focusRow(page, 'SHIP-2');
  await page.getByTestId(ids.newItem).click();
  await paste(page, 'One\nTwo');

  await expect(page.getByTestId(ids.pastePlace).locator('option')).toHaveText([
    'Top of the backlog',
    'Bottom of the backlog',
    'Below SHIP-2',
  ]);
  await page.getByTestId(ids.pasteCreate).click();
  await expect.poll(() => server.adds.length).toBe(1);
  expect(server.adds[0].sprintId).toBeNull();
  expect(server.adds[0].placement).toEqual({ slot: 'before', beforeItemId: 'id-SHIP-3' });
});

test('AddBelow_WhenSprintsOff_ShouldSendNoSprint', async ({ mount, page }) => {
  const server = await stubBacklog(page, backlogView(PLACE_ROWS));
  await stubSprintsOff(page);
  await mount(<ListMode project={PROJECT} />, route);
  await expect.poll(() => headers(page)).not.toContain('sprint');

  await page.getByTestId(ids.row).filter({ hasText: 'SHIP-2' }).focus();
  await page.keyboard.press('n');
  await page.getByTestId(ids.addTitle).fill('Under a planned row');
  await page.keyboard.press('Enter');

  await expect.poll(() => server.adds.length).toBe(1);
  expect(server.adds[0].sprintId).toBeNull();
  expect(server.adds[0].placement).toEqual({ slot: 'before', beforeItemId: 'id-SHIP-3' });
});

test('Keys_WhenSprintsOff_ShouldListNoSprintKey', async ({ mount, page }) => {
  await stubBacklog(page, backlogView(ROWS));
  await stubSprintsOff(page);
  await mount(<ListMode project={PROJECT} />, route);
  await expect.poll(() => headers(page)).not.toContain('sprint');

  await page.getByTestId(ids.keysButton).click();

  await expect(page.getByTestId(ids.keysDialog)).toContainText('Move to the top');
  await expect(page.getByTestId(ids.keysDialog)).not.toContainText('sprint');
});

test('Keys_WhenSprintsOn_ShouldListTheSprintKey', async ({ mount, page }) => {
  await stubBacklog(page, backlogView(ROWS));
  await mount(<ListMode project={PROJECT} />, route);
  await expect(page.getByTestId(ids.row)).toHaveCount(2);

  await page.getByTestId(ids.keysButton).click();

  await expect(page.getByTestId(ids.keysDialog)).toContainText('Move to a sprint');
});
