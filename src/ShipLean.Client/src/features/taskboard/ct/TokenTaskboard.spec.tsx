import { expect, test } from '@playwright/experimental-ct-react';
import type { TaskboardViewDto } from '@shiplean/core/api/views';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { TaskboardSlot } from '../../../slots/TaskboardSlot';
import { taskboardTestIds as ids } from '../testIds';
import { PROJECT, SPRINT, SPRINTS } from './fixtures';
import { stubTaskboard } from './stubApi';
import { stubTokenProject, TOKEN_VIEW } from './tokenFixtures';

const route = { hooksConfig: { route: '/p/SHIP/sprints/s24/taskboard' } };
const slot = <TaskboardSlot project={PROJECT} sprint={SPRINT} sprints={SPRINTS} />;

// A sprint with nothing in it: only the empty Unparented row says which unit the project uses.
const NOTHING: TaskboardViewDto = {
  ...TOKEN_VIEW,
  rows: [
    {
      parent: null,
      offerResolve: false,
      cells: TOKEN_VIEW.columns.map((c) => ({ stateId: c.state.id, tasks: [] })),
    },
  ],
};

const rowHeader = `[data-testid="${ids.row}"][data-row="id-SHIP-141"] [data-testid="${ids.rowHeader}"]`;
const card = (key: string) => `[data-testid="${ids.card}"][data-key="${key}"]`;

test('TokenTaskboard_WhenStoryHasTaskEstimates_ShouldShowTheirSum', async ({ mount, page }) => {
  await stubTaskboard(page, TOKEN_VIEW, { holdLaterReads: true });
  await stubTokenProject(page);
  await mount(slot, route);

  const header = page.locator(rowHeader);
  await expect(header.getByTestId(estimateTestIds.sum)).toHaveText('Σ180k');
  await expect(header.getByTestId(estimateTestIds.missing)).toHaveText('+1?');
  await expect(header.getByTestId(ids.rowPoints)).toHaveText('Σ180k+1?');
  await expect(header).not.toContainText('pts');
});

test('TokenTaskboard_WhenTaskIsOver100k_ShouldBeAmberWithItsReason', async ({ mount, page }) => {
  await stubTaskboard(page, TOKEN_VIEW, { holdLaterReads: true });
  await stubTokenProject(page);
  await mount(slot, route);

  const large = page.locator(card('SHIP-173'));
  await expect(large.getByTestId(estimateTestIds.own)).toHaveText('120k');
  await expect(large.getByTestId(estimateTestIds.own)).toHaveClass(/text-caution/);
  await expect(large.getByTestId(estimateTestIds.mark)).toHaveAttribute(
    'title',
    'Own estimate: 120,000 tokens. Over 100k: consider splitting it',
  );
});

test('TokenTaskboard_WhenTaskHasNoEstimate_ShouldShowAQuestionMark', async ({ mount, page }) => {
  await stubTaskboard(page, TOKEN_VIEW, { holdLaterReads: true });
  await stubTokenProject(page);
  await mount(slot, route);

  await expect(page.locator(card('SHIP-172')).getByTestId(estimateTestIds.none)).toHaveText('?');
});

test('TokenTaskboard_WhenSprintIsEmpty_ShouldNotSpeakOfPoints', async ({ mount, page }) => {
  await stubTaskboard(page, NOTHING, { holdLaterReads: true });
  await stubTokenProject(page);
  await mount(slot, route);

  const header = page.getByTestId(ids.rowHeader);
  await expect(header).toContainText(
    "Tasks with no story or bug. They are not in the sprint's total.",
  );
  await expect(header).not.toContainText('points');
});

test('TokenTaskboard_WhenTaskHasItsOwnEstimate_ShouldDrawItInTheCardsInk', async ({
  mount,
  page,
}) => {
  await stubTaskboard(page, TOKEN_VIEW, { holdLaterReads: true });
  await stubTokenProject(page);
  await mount(slot, route);

  const own = page.locator(card('SHIP-171'));
  const ink = await own
    .getByTestId(ids.cardTitle)
    .evaluate((title) => getComputedStyle(title).color);
  await expect(own.getByTestId(estimateTestIds.own)).toHaveCSS('color', ink);
});
