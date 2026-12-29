import { expect, test } from '@playwright/experimental-ct-react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import type { SprintDto } from '@shiplean/core/api/sprints';
import { SprintHeaderHarness } from './ct/SprintHeaderHarness';
import { sprintHeaderHarnessIds as harness } from './ct/harnessIds';
import { sprintHeaderTestIds as ids } from './testIds';

// The sprint tabs of a project that estimates in tokens (SHIP-177): sprints have no capacity, so there is no Capacity tab.

const project: ProjectDto = {
  id: 'p1',
  key: 'SHIP',
  name: 'Shipping',
  description: '',
  role: 'admin',
  memberCount: 3,
  workingDays: [1, 2, 3, 4, 5],
  velocityWindow: 3,
  velocityOverride: null,
  nextItemNumber: 1,
};

const tokens: ProjectDto = { ...project, estimateUnit: 'tokens' };

const sprintOf = (id: string, name: string): SprintDto => ({
  id,
  name,
  startDate: '2026-10-19',
  endDate: '2026-10-30',
  goal: '',
  status: 'current',
  rolloverStatus: null,
  datesLabel: '19 Oct – 30 Oct',
  timeLabel: '5 days left',
});

const current = sprintOf('s24', 'Sprint 24');
const sprints = [current, sprintOf('s23', 'Sprint 23')];
const base = { variant: 'full', sprint: current, sprints, tab: 'backlog' } as const;

test('SprintTabs_WhenProjectEstimatesInTokens_ShouldHaveNoCapacityTab', async ({ mount, page }) => {
  await mount(<SprintHeaderHarness {...base} project={tokens} />);

  await expect(page.getByTestId(ids.tabBacklog)).toBeVisible();
  await expect(page.getByTestId(ids.tabDemo)).toBeVisible();
  await expect(page.getByTestId(ids.tabCapacity)).toHaveCount(0);
});

test('SprintTabs_WhenPointsProjectAndProjectsStillLoading_ShouldHaveTheCapacityTab', async ({
  mount,
  page,
}) => {
  // The projects list never answers: the tabs go by the project on screen.
  await page.route('**/api/projects', () => {});
  await mount(<SprintHeaderHarness {...base} project={project} />);

  await expect(page.getByTestId(ids.tabCapacity)).toBeVisible();
});

test('SprintPicker_WhenOnCapacityInATokenProject_ShouldGoToThePickedSprintsBacklog', async ({
  mount,
  page,
}) => {
  await mount(<SprintHeaderHarness {...base} project={tokens} tab="capacity" />);

  await page.getByTestId(ids.picker).click();
  await page.getByTestId(ids.pickerOption).filter({ hasText: 'Sprint 23' }).click();

  await expect(page.getByTestId(harness.location)).toHaveText('/p/SHIP/sprints/s23/backlog');
});
