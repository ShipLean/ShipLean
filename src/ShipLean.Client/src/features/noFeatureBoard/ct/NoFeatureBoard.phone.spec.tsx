import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { touchTestIds } from '../../../touch/testIds';
import { NoFeatureBoardSlot } from '../../../slots/NoFeatureBoardSlot';
import { FeatureBoardSlot } from '../../../slots/FeatureBoardSlot';
import { FEATURE_KEY, FEATURE_VIEW } from '../../featureBoard/ct/fixtures';
import { stubFeatureBoard } from '../../featureBoard/ct/stubFeatureBoard';
import { stubSprintsOff } from '../../shell/shellFixtures';
import { PROJECT } from '../../taskboard/ct/fixtures';
import { taskboardTestIds as ids } from '../../taskboard/testIds';
import { noFeatureBoardTestIds as boardIds } from '../testIds';
import {
  BOARD,
  BUG_ID,
  CLOSED_ID,
  closedLoose,
  longBoard,
  taskUnder,
  withTaskUnder,
} from './fixtures';
import { stubNoFeatureBoard } from './stubNoFeatureBoard';

// The No Feature board at 390 px. Runs in the CT phone project.

const route = { hooksConfig: { route: '/p/SHIP/task-boards/none' } };

const card = (page: Page, key: string) =>
  page
    .getByTestId(ids.card)
    .and(page.locator(`[data-key="${key}"]`))
    .first();
const overflow = (page: Page) =>
  page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);

test('NoFeatureBoardPhone_WhenOpened_ShouldFitAndNameTheLooseTasks', async ({ mount, page }) => {
  await stubNoFeatureBoard(page, BOARD);
  await stubSprintsOff(page);
  await mount(<NoFeatureBoardSlot project={PROJECT} />, route);

  await expect(page.getByTestId(boardIds.title)).toHaveText('No Feature');
  const loose = page.locator(`[data-testid="${ids.lane}"][data-row="unparented"]`).first();
  await expect(loose.getByTestId(ids.rowTitle)).toHaveText('Loose tasks');
  await expect(loose.getByTestId(ids.rowCount)).toHaveText('2 tasks');
  await expect(card(page, 'SHIP-182')).toBeVisible();
  expect(await overflow(page)).toBeLessThanOrEqual(0);
});

test('NoFeatureBoardPhone_WhenHundredsOfClosedRows_ShouldShowThemAsLines', async ({
  mount,
  page,
}) => {
  await stubNoFeatureBoard(page, longBoard(300));
  await stubSprintsOff(page);
  await mount(<NoFeatureBoardSlot project={PROJECT} />, route);

  await expect(card(page, 'SHIP-182')).toBeVisible();
  const line = page.getByTestId(boardIds.closedFold).first();
  await expect(line).toHaveText('Show 300 closed stories and bugs');
  await expect(page.getByTestId(ids.closedLine)).toHaveCount(0);
  await line.tap();
  await expect(page.getByTestId(ids.closedLine).first()).toBeVisible();
  await expect(line).toHaveText('Hide 300 closed stories and bugs');
  expect(await overflow(page)).toBeLessThanOrEqual(0);
});

test('NoFeatureBoardPhone_WhenMovingATaskToAStory_ShouldOfferNoParentAndNameNoSprint', async ({
  mount,
  page,
}) => {
  const server = await stubNoFeatureBoard(page, BOARD);
  await stubSprintsOff(page);
  await mount(<NoFeatureBoardSlot project={PROJECT} />, route);

  await card(page, 'SHIP-182').getByTestId(ids.cardActions).tap();
  await page.getByTestId(touchTestIds.sheet).getByText('Move to another story').tap();

  const sheet = page.getByTestId(touchTestIds.sheet);
  await expect(sheet.getByTestId(ids.storyNoParent)).toContainText('Goes with the loose tasks');
  await expect(sheet.getByTestId(ids.storyOption)).toContainText('SHIP-190 · New');
  await expect(sheet).not.toContainText(/sprint/i);
  // It is loose already: choosing No parent sends nothing.
  await sheet.getByTestId(ids.storyNoParent).tap();
  await expect(sheet).toHaveCount(0);
  expect(server.noFeatureMoves).toHaveLength(0);
});

test('FeatureBoardPhone_WhenSprintsAreOff_ShouldNameNoSprintInTheStoryPicker', async ({
  mount,
  page,
}) => {
  await stubFeatureBoard(page, FEATURE_VIEW);
  await stubSprintsOff(page);
  await mount(<FeatureBoardSlot project={PROJECT} itemKey={FEATURE_KEY} />, {
    hooksConfig: { route: `/p/SHIP/items/${FEATURE_KEY}/board` },
  });

  await card(page, 'SHIP-173').getByTestId(ids.cardActions).tap();
  await page.getByTestId(touchTestIds.sheet).getByText('Move to another story').tap();

  const sheet = page.getByTestId(touchTestIds.sheet);
  await expect(sheet.getByTestId(ids.storyOption)).toContainText('SHIP-141 · Active');
  await expect(sheet).not.toContainText(/sprint|Backlog/i);
  await expect(sheet.getByTestId(ids.storyNoParent)).toHaveCount(0);
});

test('NoFeatureBoardPhone_WhenAStorysTaskIsMadeLoose_ShouldSendNoParent', async ({
  mount,
  page,
}) => {
  const server = await stubNoFeatureBoard(page, withTaskUnder(BOARD, 0));
  await stubSprintsOff(page);
  await mount(<NoFeatureBoardSlot project={PROJECT} />, route);

  await page.getByTestId(touchTestIds.pagerChip).filter({ hasText: 'Active' }).tap();
  const task = card(page, taskUnder(BOARD.rows[0]).key);
  await task.getByTestId(ids.cardActions).tap();
  await page.getByTestId(touchTestIds.sheet).getByText('Move to another story').tap();
  await page.getByTestId(touchTestIds.sheet).getByTestId(ids.storyNoParent).tap();

  await expect.poll(() => server.noFeatureMoves.length).toBe(1);
  expect(server.noFeatureMoves[0]).toMatchObject({
    taskId: `task-under-${BUG_ID}`,
    row: { grouping: 'stories', target: null },
  });
});

test('NoFeatureBoardPhone_WhenATaskIsAddedInTheLooseRow_ShouldHaveNoParent', async ({
  mount,
  page,
}) => {
  const server = await stubNoFeatureBoard(page, BOARD);
  await stubSprintsOff(page);
  await mount(<NoFeatureBoardSlot project={PROJECT} />, route);

  const loose = page.locator(`[data-testid="${ids.lane}"][data-row="unparented"]`).first();
  await loose.getByTestId(ids.addTask).tap();
  await page.getByTestId(ids.taskTitle).fill('Renew the certificate');
  await page.getByTestId(ids.taskTitle).press('Enter');

  await expect(page.getByTestId(ids.taskTitle)).toHaveValue('');
  expect(server.creates).toHaveLength(1);
  expect(server.creates[0]).toMatchObject({
    type: 'task',
    title: 'Renew the certificate',
    parentId: null,
    sprintId: null,
  });
});

test('NoFeatureBoardPhone_WhenACardIsDroppedBelowTheDrawnOnes_ShouldGoBeforeTheFirstHidden', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 390, height: 9000 });
  const view = longBoard(60);
  const server = await stubNoFeatureBoard(page, view, { holdLaterReads: true });
  await stubSprintsOff(page);
  await mount(<NoFeatureBoardSlot project={PROJECT} />, route);

  await page.getByTestId(touchTestIds.pagerChip).filter({ hasText: 'Closed' }).tap();
  const closedPage = page.locator(
    `[data-testid="${touchTestIds.pagerPage}"][data-page-id="${CLOSED_ID}"]`,
  );
  const drawn = closedPage.getByTestId(ids.card);
  await expect(drawn).toHaveCount(50);
  // The pager slides to the page: its cards are under a finger once it has stopped.
  await expect.poll(async () => (await closedPage.boundingBox())!.x).toBeLessThan(60);

  const cdp = await page.context().newCDPSession(page);
  const touch = (type: 'touchStart' | 'touchMove' | 'touchEnd', point?: { x: number; y: number }) =>
    cdp.send('Input.dispatchTouchEvent', { type, touchPoints: point ? [point] : [] });
  const centre = async (target: ReturnType<Page['locator']>) => {
    const box = (await target.boundingBox())!;
    return { x: Math.round(box.x + box.width / 2), y: Math.round(box.y + box.height / 2) };
  };
  const from = await centre(drawn.first().getByTestId(ids.cardKey));
  const to = await centre(closedPage.getByTestId(ids.showAll));
  await touch('touchStart', from);
  // The long press lifts the card.
  await expect(page.getByTestId(touchTestIds.dragGhost)).toBeVisible();
  for (let i = 1; i <= 20; i++) {
    await touch('touchMove', { x: from.x, y: from.y + ((to.y - from.y) * i) / 20 });
  }
  await touch('touchEnd');

  await expect.poll(() => server.noFeatureMoves.length).toBe(1);
  expect(server.noFeatureMoves[0]).toMatchObject({
    taskId: closedLoose(view)[0].id,
    row: null,
    beforeItemId: closedLoose(view)[50].id,
  });
});

for (const [name, sprintsOn, hint] of [
  ['On', true, 'Shared with the Feature boards and sprint Taskboards'],
  ['Off', false, 'Shared with the Feature boards'],
] as const) {
  test(`NoFeatureBoardPhone_WhenSprintsAre${name}_ShouldSayWhatSharesTheCardSettings`, async ({
    mount,
    page,
  }) => {
    await stubNoFeatureBoard(page, BOARD);
    if (!sprintsOn) await stubSprintsOff(page);
    await mount(<NoFeatureBoardSlot project={PROJECT} />, route);

    await page.getByTestId(touchTestIds.moreButton).tap();

    await expect(
      page.getByTestId(touchTestIds.actionSheetHint).getByText(hint, { exact: true }),
    ).toBeVisible();
  });
}
