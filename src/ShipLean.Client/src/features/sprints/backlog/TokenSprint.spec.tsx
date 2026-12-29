import type { Page } from 'playwright';
import { expect, test } from '@playwright/experimental-ct-react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import type { SprintDto, SprintMetricsDto } from '@shiplean/core/api/sprints';
import type { WorkItemDto } from '@shiplean/core/api/workItems';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { TOKEN_SAMPLES } from '../../../components/estimate/ct/tokenSamples';
import { sprintsTestIds as ids } from '../testIds';
import { SprintBacklog } from './SprintBacklog';

// The sprint's Backlog in a project that estimates in tokens (SHIP-177): a total and what is left, marks, and nothing about
// points, capacity or velocity.

const project: ProjectDto = {
  id: 'p1',
  key: 'SHIP',
  name: 'Storefront',
  description: '',
  role: 'member',
  memberCount: 3,
  workingDays: [1, 2, 3, 4, 5],
  velocityWindow: 3,
  velocityOverride: null,
  nextItemNumber: 1,
  estimateUnit: 'tokens',
};

const sprint: SprintDto = {
  id: 's24',
  name: 'Sprint 24',
  startDate: '2026-10-19',
  endDate: '2026-10-30',
  goal: '',
  status: 'current',
  rolloverStatus: null,
  datesLabel: '19 Oct – 30 Oct',
  timeLabel: '5 days left',
};

const item = (
  key: string,
  type: 'story' | 'task',
  closed: boolean,
  tokens: WorkItemDto['tokens'],
  extra: { parent?: string; children?: string[] } = {},
) =>
  ({
    id: key,
    key,
    type: { id: type, name: type },
    title: `Title ${key}`,
    state: closed
      ? { id: `${type}-closed`, name: 'Closed', category: 'completed' }
      : { id: `${type}-new`, name: 'New', category: 'proposed' },
    assignee: null,
    sprint: { id: 's24', name: 'Sprint 24', status: 'current' },
    parent: extra.parent ? { id: extra.parent, key: extra.parent, title: 'Parent' } : null,
    points: null,
    revision: 1,
    children: (extra.children ?? []).map((id) => ({ id })),
    tokens,
  }) as unknown as WorkItemDto;

const items = [
  item('SHIP-1', 'story', false, TOKEN_SAMPLES.sumOnly, { children: ['SHIP-2', 'SHIP-3'] }),
  item('SHIP-2', 'task', true, TOKEN_SAMPLES.largeTask, { parent: 'SHIP-1' }),
  item('SHIP-3', 'task', false, TOKEN_SAMPLES.none, { parent: 'SHIP-1' }),
  item('SHIP-4', 'task', false, TOKEN_SAMPLES.own),
];

// The figures are the server's, deliberately not what the rows would add up to.
const metrics: SprintMetricsDto = {
  sprintId: 's24',
  committed: 0,
  completed: 0,
  remaining: 0,
  burndown: [],
  workingDays: ['2026-10-19'],
  tokens: { total: 470_000, left: 150_000, unestimated: 1 },
};

async function stub(page: Page) {
  const asked: string[] = [];
  page.on('request', (request) => asked.push(new URL(request.url()).pathname));
  await page.route('**/api/sprints/s24/metrics', (route) => route.fulfill({ json: metrics }));
  await page.route('**/api/projects/p1/work-items', (route) => route.fulfill({ json: items }));
  await page.route('**/api/projects/p1/states', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/projects/p1/members', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/me', (route) => route.fulfill({ json: { id: 'u1', name: 'Priya' } }));
  return asked;
}

test('SprintBacklog_WhenProjectEstimatesInTokens_ShouldShowTheServersTotalsAndTheCounts', async ({
  mount,
  page,
}) => {
  await stub(page);
  await mount(<SprintBacklog project={project} sprint={sprint} />);

  await expect(page.getByTestId(ids.kpiCommitted)).toHaveText('470k +1?tokens');
  await expect(page.getByTestId(ids.kpiRemaining)).toHaveText('150ktokens');
  await expect(page.getByTestId(ids.kpiCompleted)).toHaveText('1 / 3tasks');
  await expect(page.getByTestId(ids.kpiDaysLeft)).toHaveText('5 days left');
  const estimated = page.getByTestId(ids.kpiCommitted).getByTestId(estimateTestIds.total);
  await expect(estimated).toHaveAttribute('title', '470,000 tokens, plus 1 unestimated');
  await expect(page.getByTestId(ids.kpiRow)).toContainText('Estimated');
});

test('SprintBacklog_WhenProjectEstimatesInTokens_ShouldMarkStoriesAndTasks', async ({
  mount,
  page,
}) => {
  await stub(page);
  await mount(<SprintBacklog project={project} sprint={sprint} />);

  const table = page.getByTestId(ids.table);
  await expect(table.getByRole('columnheader', { name: 'Estimate' })).toBeVisible();
  await expect(table.getByRole('columnheader', { name: 'Pts' })).toHaveCount(0);
  const marks = (rows: string) => page.getByTestId(rows).getByTestId(estimateTestIds.mark);
  await expect(marks(ids.storyRow)).toHaveText(['Σ590k+1?']);
  await expect(marks(ids.taskRow)).toHaveText(['120k', '?', '600k']);
});

test('SprintBacklog_WhenProjectEstimatesInTokens_ShouldHaveNoBurndownPointsOrCapacityRequest', async ({
  mount,
  page,
}) => {
  const asked = await stub(page);
  await mount(<SprintBacklog project={project} sprint={sprint} />);

  await expect(page.getByTestId(ids.kpiCommitted)).toBeVisible();
  await expect(page.getByTestId(ids.rail)).toBeVisible();
  await expect(page.getByTestId(ids.storyRow)).toHaveCount(1);
  await expect(page.getByTestId(ids.burndown)).toHaveCount(0);
  await expect(page.getByTestId(ids.burndownEmpty)).toHaveCount(0);
  await expect(page.getByTestId(ids.railPoints)).toHaveCount(0);
  await expect(page.getByTestId(ids.kpiCapacityEdit)).toHaveCount(0);
  await page.waitForLoadState('networkidle');
  expect(asked).toContain('/api/sprints/s24/metrics');
  expect(asked.filter((path) => /capacity|velocity|forecast/.test(path))).toEqual([]);
});

test('SprintBacklog_WhenNothingIsEstimated_ShouldMarkLeftLikeEstimated', async ({
  mount,
  page,
}) => {
  await stub(page);
  await page.route('**/api/sprints/s24/metrics', (route) =>
    route.fulfill({ json: { ...metrics, tokens: { total: 0, left: 0, unestimated: 4 } } }),
  );
  await mount(<SprintBacklog project={project} sprint={sprint} />);

  const left = page.getByTestId(ids.kpiRemaining).getByTestId(estimateTestIds.total);
  await expect(left).toHaveText('?');
  await expect(left).toHaveAttribute('title', 'Not estimated: 4 items');
  await expect(left).toHaveClass(/text-caution/);
  await expect(page.getByTestId(ids.kpiRemaining)).toHaveText('?tokens');
});
