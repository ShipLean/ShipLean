import type { Page } from 'playwright';
import { expect, test } from '@playwright/experimental-ct-react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import type { SprintDto } from '@shiplean/core/api/sprints';
import { componentTestIds } from '../../../components/testIds';
import { sprintsTestIds as ids } from '../testIds';
import { SprintsList } from './SprintsList';

// All sprints in a project that estimates in tokens (SHIP-177): no velocity, capacity or points.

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

const sprintOf = (n: number, status: SprintDto['status']): SprintDto => ({
  id: `s${n}`,
  name: `Sprint ${n}`,
  startDate: `2026-10-0${n - 20}`,
  endDate: '2026-10-16',
  goal: 'Check out with a saved card',
  status,
  rolloverStatus: null,
  datesLabel: '5 Oct – 16 Oct',
  timeLabel: '',
});

const sprints = [sprintOf(23, 'past'), sprintOf(24, 'current'), sprintOf(25, 'future')];

async function stub(page: Page) {
  const asked: string[] = [];
  page.on('request', (request) => asked.push(new URL(request.url()).pathname));
  // What the server answers in a token project, were it asked (SHIP-177 C6).
  await page.route('**/api/projects/p1/velocity', (route) =>
    route.fulfill({ json: { window: 3, sprints: [], average: 0, override: null } }),
  );
  await page.route('**/api/sprints/*/metrics', (route) =>
    route.fulfill({ json: { committed: 0, completed: 0, remaining: 0, burndown: [] } }),
  );
  await page.route('**/api/sprints/*/capacity', (route) =>
    route.fulfill({ json: { members: [], teamTotal: 0 } }),
  );
  return asked;
}

test('SprintsList_WhenProjectEstimatesInTokens_ShouldHaveNoVelocityCapacityOrPoints', async ({
  mount,
  page,
}) => {
  const asked = await stub(page);
  await mount(<SprintsList project={project} sprints={sprints} />);

  await expect(page.getByTestId(ids.listRow)).toHaveCount(3);
  await expect(page.getByTestId(ids.rowGoal).first()).toHaveText('Check out with a saved card');
  await expect(page.getByTestId(componentTestIds.chip).first()).toHaveText('Current');
  await expect(page.getByTestId(ids.rowEdit)).toHaveCount(3);
  await expect(page.getByTestId(ids.velocity)).toHaveCount(0);
  await expect(page.getByTestId(ids.rowCapacity)).toHaveCount(0);
  await expect(page.getByTestId(ids.rowCommitted)).toHaveCount(0);
  await expect(page.getByTestId(ids.rowCompleted)).toHaveCount(0);
  await expect(page.getByTestId(ids.list).getByRole('columnheader')).toHaveText([
    'Sprint',
    'Dates',
    'Status',
    'Goal',
    'Actions',
  ]);
  await page.waitForLoadState('networkidle');
  expect(asked.filter((path) => /velocity|forecast|capacity|metrics/.test(path))).toEqual([]);
});
