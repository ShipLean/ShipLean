import type { Page } from 'playwright';
import { expect, test } from '@playwright/experimental-ct-react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import type { SprintDto } from '@shiplean/core/api/sprints';
import { touchTestIds } from '../../../touch/testIds';
import { sprintsTestIds as ids } from '../testIds';
import { SprintsList } from './SprintsList';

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
  startDate: '2026-10-05',
  endDate: '2026-10-16',
  goal: 'Check out with a saved card',
  status: 'current',
  rolloverStatus: null,
  datesLabel: '5 Oct – 16 Oct',
  timeLabel: '',
};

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

test('SprintsList_WhenProjectEstimatesInTokensOnAPhone_ShouldShowNoPointsOrCapacity', async ({
  mount,
  page,
}) => {
  const asked = await stub(page);
  await mount(<SprintsList project={project} sprints={[sprint]} />);

  const row = page.getByTestId(ids.listRow);
  await expect(row.getByTestId(ids.rowGoal)).toHaveText('Check out with a saved card');
  await expect(page.getByTestId(ids.velocity)).toHaveCount(0);
  await expect(page.getByTestId(ids.rowCapacity)).toHaveCount(0);
  await expect(page.getByTestId(ids.rowCommitted)).toHaveCount(0);
  await expect(page.getByTestId(ids.rowCompleted)).toHaveCount(0);

  await row.getByTestId(touchTestIds.moreButton).click();
  const sheet = page.getByRole('dialog');
  await expect(sheet).toContainText('Taskboard');
  await expect(sheet).not.toContainText('Capacity');
  await expect(sheet).not.toContainText('pts');
  await page.waitForLoadState('networkidle');
  expect(asked.filter((path) => /velocity|forecast|capacity|metrics/.test(path))).toEqual([]);
});

test('SprintsList_WhenATokenProjectHasNoSprintsOnAPhone_ShouldSayNothingOfPointsOrVelocity', async ({
  mount,
  page,
}) => {
  await stub(page);
  await mount(<SprintsList project={project} sprints={[]} />);

  const empty = page.getByTestId(ids.listEmpty);
  await expect(empty).toContainText('A sprint is a timebox the team commits work to.');
  await expect(empty).not.toContainText(/points|velocity/i);
});

test('SprintsList_WhenAPastSprintInATokenProjectOnAPhone_ShouldHaveNoFootnoteAboutPoints', async ({
  mount,
  page,
}) => {
  await stub(page);
  await mount(<SprintsList project={project} sprints={[{ ...sprint, status: 'past' }]} />);

  await page.getByTestId(ids.listRow).getByTestId(touchTestIds.moreButton).click();
  const sheet = page.getByRole('dialog');
  await expect(sheet).toContainText('Taskboard');
  await expect(sheet).not.toContainText('Ended.');
  await expect(sheet).not.toContainText('points');
});
