import { expect, test } from '@playwright/experimental-ct-react';
import type { TokenEstimateDto } from '@shiplean/core/api/estimates';
import type { ChildSummaryDto, WorkItemDto } from '@shiplean/core/api/workItems';
import { TOKEN_SAMPLES } from '../../../components/estimate/ct/tokenSamples';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { story } from '../ct/fixtures';
import { stubApi } from '../ct/stubApi';
import { WorkItemDetailsHarness } from '../ct/WorkItemDetailsHarness';
import { workItemTestIds as ids } from '../testIds';

const route = { hooksConfig: { route: '/p/SHIP/items/SHIP-141' } };
const task = (number: number, tokens?: TokenEstimateDto): ChildSummaryDto => ({
  id: `t${number}`,
  key: `SHIP-${number}`,
  type: { id: 'task', name: 'Task' },
  title: `Task ${number}`,
  state: { id: 's-t-active', name: 'In Progress', category: 'inProgress' },
  assignee: null,
  points: null,
  tokens,
});

test('TaskRows_WhenTokenProject_ShouldMarkEachBeforeItsState', async ({ mount, page }) => {
  await stubApi(page, {
    ...story,
    tokens: TOKEN_SAMPLES.sumOnly,
    children: [
      task(142, TOKEN_SAMPLES.largeTask),
      task(143, TOKEN_SAMPLES.sumOnly),
      task(144, TOKEN_SAMPLES.none),
    ],
  });
  const screen = await mount(<WorkItemDetailsHarness itemKey="SHIP-141" />, route);

  const rows = screen.getByTestId(ids.taskRow);
  const mark = (row: number) => rows.nth(row).getByTestId(estimateTestIds.mark);
  await expect(mark(0)).toHaveText('120k');
  await expect(mark(0).getByTestId(estimateTestIds.own)).toHaveClass(/text-caution/);
  await expect(mark(1)).toHaveText('Σ590k+1?');
  await expect(mark(2)).toHaveText('?');
  const markBox = (await mark(0).boundingBox())!;
  const state = (await rows.nth(0).getByTestId(ids.taskState).boundingBox())!;
  expect(markBox.x + markBox.width).toBeLessThanOrEqual(state.x);
});

test('TaskRows_WhenPointsProject_ShouldHaveNoMark', async ({ mount, page }) => {
  await stubApi(page, { ...story, children: [task(142)] });
  const screen = await mount(<WorkItemDetailsHarness itemKey="SHIP-141" />, route);

  await expect(screen.getByTestId(ids.taskRow)).toBeVisible();
  await expect(screen.getByTestId(estimateTestIds.mark)).toHaveCount(0);
});

test('TasksSection_WhenTaskAddedInTokenProject_ShouldReadTheSumAgain', async ({ mount, page }) => {
  const before: WorkItemDto = {
    ...story,
    tokens: TOKEN_SAMPLES.sumOnly,
    children: [task(142, TOKEN_SAMPLES.largeTask)],
  };
  const api = await stubApi(page, before);
  await page.route('**/api/work-items', (request) => {
    api.setCurrent({
      ...before,
      tokens: { ...TOKEN_SAMPLES.sumOnly, childSum: 710_000, unestimated: 2 },
      children: [...before.children, task(143, TOKEN_SAMPLES.none)],
    });
    return request.fulfill({
      contentType: 'application/json',
      body: JSON.stringify({ id: 't143', key: 'SHIP-143', revision: 1, changes: [], notices: [] }),
    });
  });
  const screen = await mount(<WorkItemDetailsHarness itemKey="SHIP-141" />, route);
  const field = screen.getByTestId(estimateTestIds.fieldInput);
  await expect(field).toHaveAttribute('placeholder', 'Σ590k');

  await screen.getByTestId(ids.taskAdd).click();
  await screen.getByTestId(ids.taskInput).fill('Task 143');
  await screen.getByTestId(ids.taskSubmit).click();

  await expect(field).toHaveAttribute('placeholder', 'Σ710k');
  await expect(screen.getByTestId(estimateTestIds.fieldNote)).toContainText('plus 2 unestimated');
  await expect(screen.getByTestId(ids.taskRow).nth(1).getByTestId(estimateTestIds.mark)).toHaveText(
    '?',
  );
});
