import { expect, test } from '@playwright/experimental-ct-react';
import { componentTestIds } from '../../../components/testIds';
import { ToastHost } from '../../../components/ToastHost';
import { TaskboardSlot } from '../../../slots/TaskboardSlot';
import { backlogTestIds } from '../../backlog/testIds';
import { taskboardTestIds as ids } from '../testIds';
import { PROJECT, SPRINT, SPRINTS, VIEW, withLockedStory } from './fixtures';
import { GridHarness } from './GridHarness';
import { stubTaskboard } from './stubApi';

const route = { hooksConfig: { route: '/p/SHIP/sprints/s24/taskboard' } };
const board = (
  <>
    <TaskboardSlot project={PROJECT} sprint={SPRINT} sprints={SPRINTS} />
    <ToastHost />
  </>
);
const NOTE = 'Locked while Claude works. Stop the agent to move it yourself.';

test('TaskboardGrid_WhenGivenASubsetOfRows_ShouldDrawAndCountOnlyThose', async ({
  mount,
  page,
}) => {
  // The second row alone: one task, in Closed.
  await mount(<GridHarness rowIndexes={[1]} />, route);

  await expect(page.getByTestId(ids.row)).toHaveCount(1);
  await expect(page.getByTestId(ids.columnCount)).toHaveText(['0', '0', '1']);
});

test('TaskboardGrid_WhenGivenAllRows_ShouldCountEveryTask', async ({ mount, page }) => {
  await mount(<GridHarness rowIndexes={[0, 1, 2]} />, route);

  await expect(page.getByTestId(ids.columnCount)).toHaveText(['2', '1', '2']);
});

test('TaskboardGrid_WhenItsScrollerScrolls_ShouldKeepTheColumnHeadersAtTheTop', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 901, height: 500 });
  await mount(<GridHarness rowIndexes={[0, 1, 2]} scrollerHeight={160} extraColumns={2} />, route);
  const scroller = page.getByTestId('scroller');
  const header = page.getByTestId(ids.columnHeader).first();

  const top = (await scroller.boundingBox())!.y;
  await scroller.evaluate((el) => el.scrollTo({ top: el.scrollHeight }));
  await expect.poll(() => scroller.evaluate((el) => el.scrollTop)).toBeGreaterThan(0);
  await expect.poll(async () => (await header.boundingBox())!.y).toBeCloseTo(top, 0);

  // Narrow: the same scroller scrolls sideways, so no column is lost.
  expect(await scroller.evaluate((el) => el.scrollWidth > el.clientWidth)).toBe(true);
});

test('TaskboardGrid_WhenATaskTitleHasAWordWiderThanTheCard_ShouldWrapItInsideTheCard', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 600, height: 500 });
  const longWord = 'AskOwnerSql_WhenOwnerIsALiveMember_ShouldCoalesceToOrAcrossEveryAgeBoundary';
  await mount(
    <GridHarness rowIndexes={[2]} retitle={{ 'SHIP-182': `Mutation evidence for ${longWord}` }} />,
    route,
  );
  const card = page.getByTestId(ids.card);
  const title = page.getByTestId(ids.cardTitle);

  const cardBox = (await card.boundingBox())!;
  const titleBox = (await title.boundingBox())!;
  expect(titleBox.x + titleBox.width).toBeLessThanOrEqual(cardBox.x + cardBox.width);
  expect(await title.evaluate((el) => el.scrollWidth <= el.clientWidth)).toBe(true);
});

test('TaskboardGrid_WhenParentCrumbIsShort_ShouldKeepWordsWhole', async ({ mount, page }) => {
  await page.setViewportSize({ width: 600, height: 500 });
  await mount(<GridHarness rowIndexes={[2]} peopleFeatureTitle="Reporting" />, route);
  const feature = page.getByTestId(ids.cardParentFeature).first();

  // One line: a Range over the word has a single client rect, and the element is no taller than a line of its text.
  const lines = await feature.evaluate((el) => {
    const range = document.createRange();
    range.selectNodeContents(el);
    return range.getClientRects().length;
  });
  expect(lines).toBe(1);
});

test('Taskboard_WhenAStoryIsLocked_ShouldLockItsStateAndStillMoveItsTasks', async ({
  mount,
  page,
}) => {
  const server = await stubTaskboard(page, withLockedStory(VIEW), { holdLaterReads: true });
  await mount(board, route);
  const row = page.locator(`[data-testid="${ids.row}"][data-row="id-SHIP-141"]`);
  const header = row.getByTestId(ids.rowHeader);

  await expect(header.getByTestId(backlogTestIds.rowLock)).toHaveAccessibleName(
    'Claude is working',
  );
  await expect(header.getByTestId(componentTestIds.stateLockIcon)).toBeVisible();
  await expect(header.locator('select')).toHaveCount(0);
  const state = header.getByTestId(ids.rowState);
  await expect(state).toHaveAccessibleName('State of SHIP-141: Active, Claude is working');
  await state.click();
  await expect(page.getByTestId(componentTestIds.stateMenuLockedNote)).toHaveText(NOTE);
  const closed = page.getByTestId(componentTestIds.stateMenuOption).filter({ hasText: 'Closed' });
  await expect(closed).toHaveAttribute('aria-disabled', 'true');
  // The menu lies over the rows below: every option is what a pointer meets.
  const onTop = await page.getByTestId(componentTestIds.stateMenuOption).evaluateAll((els) =>
    els.map((el) => {
      const box = el.getBoundingClientRect();
      return el.contains(document.elementFromPoint(box.x + box.width / 2, box.y + box.height / 2));
    }),
  );
  expect(onTop).toEqual([true, true, true]);
  await closed.click({ force: true });
  await page.keyboard.press('Escape');

  const card = row.getByTestId(ids.card).filter({ hasText: 'SHIP-173' });
  const target = page.locator(
    `[data-testid="${ids.row}"][data-row="id-SHIP-141"] [data-testid="${ids.cell}"][data-state="t-active"]`,
  );
  const from = (await card.boundingBox())!;
  const to = (await target.boundingBox())!;
  await page.mouse.move(from.x + from.width / 2, from.y + from.height / 2);
  await page.mouse.down();
  await page.mouse.move(from.x + from.width / 2 + 8, from.y + from.height / 2 + 8, { steps: 4 });
  await page.mouse.move(to.x + to.width / 2, to.y + to.height - 8, { steps: 12 });
  await page.mouse.up();

  await expect.poll(() => server.moves.length).toBe(1);
  expect(server.moves[0]).toMatchObject({ taskId: 'id-SHIP-173', stateId: 't-active' });
  expect(server.patches).toHaveLength(0);
});

test('Taskboard_WhenAllTasksAreDoneAndTheStoryIsLocked_ShouldNotOfferToClose', async ({
  mount,
  page,
}) => {
  await stubTaskboard(page, withLockedStory(VIEW, { allDone: true }), { holdLaterReads: true });
  await mount(board, route);
  const offer = page.getByTestId(ids.rowOffer);

  await expect(offer.getByTestId(ids.rowOfferResolve)).toBeDisabled();
  await expect(offer).toContainText(NOTE);
  await expect(offer.getByTestId(ids.rowOfferDismiss)).toBeEnabled();
});

test('TaskboardRowState_WhenTheServerAnswersStateLocked_ShouldKeepTheStateAndSayWhy', async ({
  mount,
  page,
}) => {
  const message = 'SHIP-141 stays in Active: Claude has been working on it since 14:02.';
  const server = await stubTaskboard(page, VIEW, {
    holdLaterReads: true,
    patchAnswer: { status: 409, body: { error: message, code: 'state_locked' } },
  });
  await mount(board, route);
  const select = page
    .locator(`[data-testid="${ids.row}"][data-row="id-SHIP-141"]`)
    .getByTestId(ids.rowState);

  await select.selectOption('ps-closed');

  await expect(page.getByTestId(componentTestIds.toast)).toContainText(message);
  await expect(select).toHaveValue('ps-active');
  await expect.poll(() => server.reads).toBe(2);
});

test('Taskboard_WhenTheLockedStateNameIsLong_ShouldCutTheNameAndKeepTheLock', async ({
  mount,
  page,
}) => {
  // Narrow enough for the row header to be at its least width.
  await page.setViewportSize({ width: 1000, height: 700 });
  const locked = withLockedStory(VIEW);
  const name = 'Waiting for customer feedback';
  await stubTaskboard(
    page,
    {
      ...locked,
      rows: locked.rows.map((row) =>
        row.parent?.key === 'SHIP-141'
          ? { ...row, parent: { ...row.parent, state: { ...row.parent.state, name } } }
          : row,
      ),
    },
    { holdLaterReads: true },
  );
  await mount(board, route);
  const header = page
    .locator(`[data-testid="${ids.row}"][data-row="id-SHIP-141"]`)
    .getByTestId(ids.rowHeader);

  const card = (await header.getByTestId(ids.rowCard).boundingBox())!;
  for (const part of [backlogTestIds.rowLock, ids.rowProgress]) {
    const box = (await header.getByTestId(part).boundingBox())!;
    expect(box.x + box.width).toBeLessThanOrEqual(card.x + card.width);
  }
  expect((await header.getByTestId(ids.rowProgress).boundingBox())!.height).toBeLessThan(20);
  const cut = header.getByTestId(ids.rowState).getByTitle(name).getByText(name);
  expect(await cut.evaluate((el) => el.scrollWidth > el.clientWidth)).toBe(true);
});

test('Taskboard_WhenTheLockedMenuReachesTheNextRow_ShouldLieOverIt', async ({ mount, page }) => {
  // A long note and an offer under the picker put the first option over the next row's header.
  const locked = withLockedStory(VIEW, {
    allDone: true,
    agentName: 'Release notes and changelog agent',
  });
  await stubTaskboard(page, locked, { holdLaterReads: true });
  await mount(board, route);

  await page
    .locator(`[data-testid="${ids.row}"][data-row="id-SHIP-141"]`)
    .getByTestId(ids.rowState)
    .click();
  const options = page.getByTestId(componentTestIds.stateMenuOption);
  await expect(options).toHaveCount(4);
  const onTop = await options.evaluateAll((els) =>
    els.map((el) => {
      const box = el.getBoundingClientRect();
      return el.contains(document.elementFromPoint(box.x + box.width / 2, box.y + box.height / 2));
    }),
  );
  expect(onTop).toEqual([true, true, true, true]);
});
