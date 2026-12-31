import { expect, test } from '@playwright/experimental-ct-react';
import type { Locator, Page } from 'playwright';
import { componentTestIds } from '../../../components/testIds';
import { ToastHost } from '../../../components/ToastHost';
import { NoFeatureBoardSlot } from '../../../slots/NoFeatureBoardSlot';
import { stubSprintsOff } from '../../shell/shellFixtures';
import { PROJECT } from '../../taskboard/ct/fixtures';
import { taskboardTestIds as ids } from '../../taskboard/testIds';
import { pagesTestIds } from '../../pages/testIds';
import { noFeatureBoardTestIds as boardIds } from '../testIds';
import {
  ACTIVE_ID,
  BOARD,
  BUG_ID,
  CLOSED_ID,
  NEW_ID,
  closedLoose,
  longBoard,
  withTaskUnder,
} from './fixtures';
import { stubNoFeatureBoard } from './stubNoFeatureBoard';

const route = { hooksConfig: { route: '/p/SHIP/task-boards/none' } };
const slot = (
  <>
    <NoFeatureBoardSlot project={PROJECT} />
    <ToastHost />
  </>
);

const card = (page: Page, key: string) =>
  page.getByTestId(ids.card).and(page.locator(`[data-key="${key}"]`));
const cell = (page: Page, row: string, state: string) =>
  page.locator(`[data-testid="${ids.cell}"][data-row="${row}"][data-state="${state}"]`);

// Picks the card up with the pointer and puts it down on a cell.
async function drag(page: Page, from: Locator, to: Locator) {
  await to.scrollIntoViewIfNeeded();
  await expect(from).toBeVisible();
  await expect(to).toBeVisible();
  const a = (await from.boundingBox())!;
  const b = (await to.boundingBox())!;
  const startX = a.x + a.width / 2;
  const startY = a.y + a.height / 2;
  await page.mouse.move(startX, startY);
  await page.mouse.down();
  await page.mouse.move(startX + 6, startY + 6, { steps: 4 });
  await page.mouse.move(b.x + b.width / 2, b.y + b.height - 8, { steps: 12 });
  await page.mouse.up();
}

test('NoFeatureBoard_WhenOpened_ShouldShowLooseStoriesAndTasks', async ({ mount, page }) => {
  const server = await stubNoFeatureBoard(page, BOARD);
  await stubSprintsOff(page);
  await mount(slot, route);

  await expect(page.getByTestId(boardIds.title)).toHaveText('No Feature');
  await expect(page.getByTestId(boardIds.stories)).toHaveText('0 of 1 stories and bugs closed');
  await expect(page.getByTestId(boardIds.points)).toHaveText('0/2 pts');
  await expect(page.getByTestId(boardIds.looseTasks)).toHaveText('2 loose tasks');
  await expect(page.getByTestId(boardIds.bar)).toHaveCount(0);
  await expect(page.getByTestId(boardIds.tokens)).toHaveCount(0);

  const rows = page.getByTestId(ids.row);
  await expect(rows).toHaveCount(2);
  await expect(rows.nth(0)).toHaveAttribute('data-row', BUG_ID);
  await expect(rows.nth(0)).toContainText('Favicon missing on receipts');
  await expect(rows.nth(1)).toHaveAttribute('data-row', 'unparented');
  await expect(rows.nth(1).getByTestId(ids.rowTitle)).toHaveText('Loose tasks');
  await expect(rows.nth(1).getByTestId(ids.card)).toHaveCount(2);
  const board = page.getByTestId(pagesTestIds.slotNoFeatureBoard);
  await expect(board).toContainText('Tasks with no story or bug.');
  await expect(board).not.toContainText(/sprint/i);
  expect(server.noFeatureReads).toBe(1);
});

test('NoFeatureBoard_WhenGroupedByPeople_ShouldShowThePeopleRows', async ({ mount, page }) => {
  await stubNoFeatureBoard(page, BOARD, { saved: { groupBy: 'people' } });
  await stubSprintsOff(page);
  await mount(slot, route);

  await expect(page.getByTestId(ids.rowTitle)).toHaveText(['Unassigned', 'Tom Okafor']);
});

test('NoFeatureBoard_WhenTheReadFails_ShouldOfferRetry', async ({ mount, page }) => {
  const server = await stubNoFeatureBoard(page, BOARD, { failReads: 1 });
  await stubSprintsOff(page);
  await mount(slot, route);

  await expect(page.getByTestId(boardIds.loadFailed)).toContainText('could not be loaded');
  await page.getByTestId(boardIds.retry).click();

  await expect(page.getByTestId(ids.row)).toHaveCount(2);
  await expect(page.getByTestId(boardIds.loadFailed)).toHaveCount(0);
  expect(server.noFeatureReads).toBe(2);
});

test('NoFeatureBoard_WhenATaskIsDragged_ShouldSendTheMove', async ({ mount, page }) => {
  const server = await stubNoFeatureBoard(page, BOARD, { holdLaterReads: true });
  await stubSprintsOff(page);
  await mount(slot, route);

  await drag(page, card(page, 'SHIP-182'), cell(page, BUG_ID, ACTIVE_ID));

  await expect.poll(() => server.noFeatureMoves.length).toBe(1);
  expect(server.noFeatureMoves[0]).toMatchObject({
    stateId: ACTIVE_ID,
    row: { grouping: 'stories', target: BUG_ID },
    method: 'drag',
  });
  expect(server.moves).toHaveLength(0);
});

test('NoFeatureBoard_WhenDraggedWithinTheLooseRow_ShouldSendNoRow', async ({ mount, page }) => {
  const server = await stubNoFeatureBoard(page, BOARD, { holdLaterReads: true });
  await stubSprintsOff(page);
  await mount(slot, route);

  await drag(page, card(page, 'SHIP-182'), cell(page, 'unparented', CLOSED_ID));

  await expect.poll(() => server.noFeatureMoves.length).toBe(1);
  expect(server.noFeatureMoves[0]).toMatchObject({ stateId: CLOSED_ID, row: null });
});

test('NoFeatureBoard_WhenTheMoveConflicts_ShouldPutTheCardBackAndSaySo', async ({
  mount,
  page,
}) => {
  // Later reads never answer, so only the page itself can put the card back.
  const server = await stubNoFeatureBoard(page, BOARD, { holdLaterReads: true, conflict: true });
  await stubSprintsOff(page);
  await mount(slot, route);

  await drag(page, card(page, 'SHIP-182'), cell(page, BUG_ID, ACTIVE_ID));

  await expect.poll(() => server.noFeatureMoves.length).toBe(1);
  await expect(page.getByTestId(componentTestIds.toast)).toContainText(
    'SHIP-182 was changed by someone else, so it went back.',
  );
  await expect(cell(page, 'unparented', NEW_ID).getByTestId(ids.card)).toHaveCount(1);
  await expect(cell(page, BUG_ID, ACTIVE_ID).getByTestId(ids.card)).toHaveCount(0);
});

test('NoFeatureBoard_WhenAStoryIsAdded_ShouldHaveNoFeature', async ({ mount, page }) => {
  const server = await stubNoFeatureBoard(page, BOARD);
  await stubSprintsOff(page);
  await mount(slot, route);

  await page.getByTestId(ids.addStory).click();
  await expect(page.getByTestId(ids.addStoryType).locator('option')).toHaveText([
    'User Story',
    'Bug',
  ]);
  await expect(page.getByTestId(ids.addStoryTitle)).toHaveAttribute(
    'placeholder',
    'Title, then Enter to add with no Feature',
  );
  await page.getByTestId(ids.addStoryTitle).fill('Fix the favicon');
  await page.getByTestId(ids.addStoryTitle).press('Enter');

  await expect(page.getByTestId(ids.addStoryTitle)).toHaveValue('');
  expect(server.creates).toHaveLength(1);
  expect(server.creates[0]).toMatchObject({
    type: 'story',
    title: 'Fix the favicon',
    parentId: null,
    sprintId: null,
  });
  // The board is read again with the new item on it.
  await expect.poll(() => server.noFeatureReads).toBe(2);
});

test('NoFeatureBoard_WhenNothingHasPoints_ShouldShowABarOfStoriesAndNoPoints', async ({
  mount,
  page,
}) => {
  await stubNoFeatureBoard(page, {
    ...BOARD,
    summary: {
      ...BOARD.summary,
      storiesClosed: 1,
      storiesInProgress: 2,
      storiesTotal: 4,
      pointsDone: null,
      pointsInProgress: null,
      pointsTotal: null,
      looseTasks: 1,
    },
  });
  await stubSprintsOff(page);
  await mount(slot, route);

  const bar = page.getByTestId(boardIds.bar);
  await expect(bar).toHaveAttribute('data-done', '25');
  await expect(bar).toHaveAttribute('data-in-progress', '50');
  await expect(page.getByTestId(boardIds.points)).toHaveCount(0);
  await expect(page.getByTestId(boardIds.looseTasks)).toHaveText('1 loose task');
});

test('NoFeatureBoard_WhenATokenProject_ShouldShowTokensAndLeftAndNoPoints', async ({
  mount,
  page,
}) => {
  await stubNoFeatureBoard(page, {
    ...BOARD,
    summary: {
      ...BOARD.summary,
      pointsDone: null,
      pointsInProgress: null,
      pointsTotal: null,
      tokens: { total: 180000, left: 120000, unestimated: 0 },
    },
  });
  await stubSprintsOff(page);
  await mount(slot, route);

  await expect(page.getByTestId(boardIds.tokens)).toHaveText('180k tokens, 120k left');
  await expect(page.getByTestId(boardIds.bar)).toBeVisible();
  await expect(page.getByTestId(boardIds.points)).toHaveCount(0);
});

test('NoFeatureBoard_WhenHundredsOfClosedRows_ShouldStartThemClosedAndStillMoveACard', async ({
  mount,
  page,
}) => {
  const server = await stubNoFeatureBoard(page, longBoard(300), { holdLaterReads: true });
  await stubSprintsOff(page);
  await mount(slot, route);

  await page.getByTestId(boardIds.closedFold).click();
  await expect(page.getByTestId(ids.row)).toHaveCount(302);
  await expect(page.locator(`[data-testid="${ids.row}"][data-collapsed="true"]`)).toHaveCount(300);
  // The loose row is last and very tall here: the drop is on the card at the top of its Active cell.
  await drag(page, card(page, 'SHIP-182'), card(page, 'SHIP-183'));
  await expect.poll(() => server.noFeatureMoves.length).toBe(1);
  expect(server.noFeatureMoves[0]).toMatchObject({ stateId: ACTIVE_ID, row: null });
});

const looseClosed = (page: Page) => cell(page, 'unparented', CLOSED_ID);

test('NoFeatureBoard_WhenStoriesAreClosed_ShouldFoldThemBehindOneLine', async ({ mount, page }) => {
  // The first closed bug has a task in Active: the column count has it while its row is folded away.
  await stubNoFeatureBoard(page, withTaskUnder(longBoard(300), 1));
  await stubSprintsOff(page);
  await mount(slot, route);

  const line = page.getByTestId(boardIds.closedFold);
  await expect(line).toHaveText('Show 300 closed stories and bugs');
  await expect(line).toHaveAttribute('aria-expanded', 'false');
  await expect(page.getByTestId(ids.row)).toHaveCount(2);
  await expect(page.getByTestId(ids.columnCount)).toHaveText(['1', '2', '0', '300']);
  await expect(page.getByTestId(boardIds.stories)).toHaveText('0 of 1 stories and bugs closed');

  await line.click();
  await expect(line).toHaveText('Hide 300 closed stories and bugs');
  await expect(page.getByTestId(ids.row)).toHaveCount(302);
  // The open row stays above the line, the loose row below the closed ones.
  await expect(page.getByTestId(ids.row).first()).toHaveAttribute('data-row', BUG_ID);
  await expect(page.getByTestId(ids.row).last()).toHaveAttribute('data-row', 'unparented');

  await line.click();
  await expect(page.getByTestId(ids.row)).toHaveCount(2);
});

test('NoFeatureBoard_WhenNothingIsClosed_ShouldHaveNoFoldLine', async ({ mount, page }) => {
  await stubNoFeatureBoard(page, BOARD);
  await stubSprintsOff(page);
  await mount(slot, route);

  await expect(page.getByTestId(ids.row)).toHaveCount(2);
  await expect(page.getByTestId(boardIds.closedFold)).toHaveCount(0);
  await expect(page.getByTestId(ids.showAll)).toHaveCount(0);
});

test('NoFeatureBoard_WhenAClosedLooseCellIsLong_ShouldDrawTheFirstFifty', async ({
  mount,
  page,
}) => {
  await stubNoFeatureBoard(page, longBoard(300));
  await stubSprintsOff(page);
  await mount(slot, route);

  await expect(looseClosed(page).getByTestId(ids.card)).toHaveCount(50);
  await expect(page.getByTestId(ids.showAll)).toHaveText('Show all 300');
  await expect(page.getByTestId(ids.columnCount).last()).toHaveText('300');
  await expect(
    page.locator(`[data-testid="${ids.row}"][data-row="unparented"]`).getByTestId(ids.rowCount),
  ).toHaveText('302 tasks');

  await page.getByTestId(ids.showAll).click();
  await expect(looseClosed(page).getByTestId(ids.card)).toHaveCount(300);
  await expect(page.getByTestId(ids.showAll)).toHaveCount(0);
});

test('NoFeatureBoard_WhenDroppedBelowTheDrawnCards_ShouldGoBeforeTheFirstHidden', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 7000 });
  const view = longBoard(60);
  const server = await stubNoFeatureBoard(page, view, { holdLaterReads: true });
  await stubSprintsOff(page);
  await mount(slot, route);

  await drag(page, card(page, 'SHIP-182'), page.getByTestId(ids.showAll));

  await expect.poll(() => server.noFeatureMoves.length).toBe(1);
  expect(server.noFeatureMoves[0]).toMatchObject({
    stateId: CLOSED_ID,
    row: null,
    beforeItemId: closedLoose(view)[50].id,
  });
  // It stays on screen, after the 50 that were drawn.
  await expect(looseClosed(page).getByTestId(ids.card)).toHaveCount(51);
  await expect(looseClosed(page).getByTestId(ids.card).last()).toHaveAttribute(
    'data-key',
    'SHIP-182',
  );
});

test('NoFeatureBoard_WhenACardOfALongCellIsDroppedOnItself_ShouldSendNothing', async ({
  mount,
  page,
}) => {
  const view = longBoard(60);
  const server = await stubNoFeatureBoard(page, view, { holdLaterReads: true });
  await stubSprintsOff(page);
  await mount(slot, route);

  const first = card(page, closedLoose(view)[0].key);
  await first.scrollIntoViewIfNeeded();
  const box = (await first.boundingBox())!;
  await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2);
  await page.mouse.down();
  await page.mouse.move(box.x + box.width / 2 + 8, box.y + box.height / 2, { steps: 4 });
  await page.mouse.up();
  // A real move after it: it is the only one sent.
  await drag(page, card(page, 'SHIP-182'), card(page, 'SHIP-183'));

  await expect.poll(() => server.noFeatureMoves.length).toBe(1);
  expect(server.noFeatureMoves[0]).toMatchObject({ stateId: ACTIVE_ID });
});

test('NoFeatureBoard_WhenArrowedUpFromTheLooseRow_ShouldSkipTheFoldedRows', async ({
  mount,
  page,
}) => {
  const server = await stubNoFeatureBoard(page, longBoard(3), { holdLaterReads: true });
  await stubSprintsOff(page);
  await mount(slot, route);

  await card(page, 'SHIP-182').focus();
  await page.keyboard.press('Alt+ArrowUp');

  await expect.poll(() => server.noFeatureMoves.length).toBe(1);
  expect(server.noFeatureMoves[0]).toMatchObject({ row: { target: BUG_ID } });
});

test('NoFeatureBoard_WhenTheLooseRowIsTall_ShouldKeepItsTitleAndToggleAtTheTop', async ({
  mount,
  page,
}) => {
  await stubNoFeatureBoard(page, longBoard(300));
  await stubSprintsOff(page);
  await mount(slot, route);

  const row = page.locator(`[data-testid="${ids.row}"][data-row="unparented"]`);
  const top = (await row.boundingBox())!;
  expect(top.height).toBeGreaterThan(1000);
  for (const part of [row.getByTestId(ids.rowTitle), row.getByTestId(ids.rowToggle)]) {
    expect((await part.boundingBox())!.y - top.y).toBeLessThan(60);
  }
});
