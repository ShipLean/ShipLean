import type { Page } from 'playwright';
import { expect, test } from '@playwright/experimental-ct-react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import type { RolloverDto, RolloverItemDto, SprintDto } from '@shiplean/core/api/sprints';
import { componentTestIds } from '../../../components/testIds';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { TOKEN_SAMPLES } from '../../../components/estimate/ct/tokenSamples';
import { sprintsTestIds as ids } from '../testIds';
import { CloseSprint } from './CloseSprint';

// Closing a sprint in a project that estimates in tokens (SHIP-177): marks, and the next sprint's total from the server.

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

const ended: SprintDto = {
  id: 's24',
  name: 'Sprint 24',
  startDate: '2026-10-12',
  endDate: '2026-10-23',
  goal: '',
  status: 'past',
  rolloverStatus: null,
  datesLabel: '12 Oct – 23 Oct',
  timeLabel: 'Ended 2 days ago',
};

const unfinished = (key: string, tokens: RolloverItemDto['tokens']): RolloverItemDto => ({
  workItemId: key,
  key,
  title: `Title of ${key}`,
  type: 'story',
  state: { id: 'st', name: 'Active', category: 'inProgress' },
  assignee: null,
  points: null,
  openTasks: 1,
  totalTasks: 2,
  defaultTargetSprintId: 's25',
  tokens,
});

const rollover: RolloverDto = {
  sprint: { id: 's24', name: 'Sprint 24', status: 'past' },
  status: 'pending',
  items: [unfinished('SHIP-129', TOKEN_SAMPLES.sumOnly), unfinished('SHIP-144', TOKEN_SAMPLES.own)],
  nextSprint: { id: 's25', name: 'Sprint 25', status: 'current' },
  nextSprintCapacity: null,
  nextSprintPoints: 0,
  endsEarly: false,
  // Not what the items would add up to: the number drawn is the server's.
  nextSprintTokens: { total: 310_000, left: 310_000, unestimated: 0 },
};

async function open(
  mount: (c: React.JSX.Element) => Promise<unknown>,
  page: Page,
  over: Partial<RolloverDto> = {},
) {
  await page.route('**/api/sprints/s24/metrics', (route) =>
    route.fulfill({
      json: { sprintId: 's24', committed: 0, completed: 0, remaining: 0, burndown: [] },
    }),
  );
  await page.route('**/api/sprints/s24/rollover', (route) =>
    route.fulfill({ json: { ...rollover, ...over } }),
  );
  await mount(<CloseSprint project={project} sprint={ended} />);
  await page.getByTestId(ids.closeSprint).click();
}

test('CloseSprint_WhenProjectEstimatesInTokens_ShouldMarkEachItemAndSayNothingOfPoints', async ({
  mount,
  page,
}) => {
  await open(mount, page);

  const marks = page.getByTestId(ids.endRow).getByTestId(estimateTestIds.mark);
  await expect(marks).toHaveText(['Σ590k+1?', '600k']);
  await expect(page.getByTestId(ids.endUnfinished)).toHaveText('2 items unfinished');
  await expect(page.getByTestId(ids.endHistory)).toContainText('closed tasks stay in Sprint 24');
  const dialog = page.getByTestId(componentTestIds.dialog);
  await expect(dialog).not.toContainText(/pts|points|committed|velocity|capacity/i);
});

test('CloseSprint_WhenProjectEstimatesInTokens_ShouldHeadNoHistoryNote', async ({
  mount,
  page,
}) => {
  await open(mount, page);

  await expect(page.getByTestId(ids.endHistory)).toHaveText(
    'Open tasks move with their story; closed tasks stay in Sprint 24.',
  );
});

test('CloseSprint_WhenProjectEstimatesInTokens_ShouldNotAskForTheSprintsMetrics', async ({
  mount,
  page,
}) => {
  const asked: string[] = [];
  page.on('request', (request) => asked.push(new URL(request.url()).pathname));
  await open(mount, page);

  await expect(page.getByTestId(ids.endRow)).toHaveCount(2);
  await page.waitForLoadState('networkidle');
  expect(asked.filter((path) => path.endsWith('/metrics'))).toEqual([]);
});

test('CloseSprint_WhenProjectEstimatesInTokens_ShouldShowTheServersTotalForTheNextSprint', async ({
  mount,
  page,
}) => {
  await open(mount, page);

  const after = page.getByTestId(ids.endAfter);
  await expect(after).toHaveText('Sprint 25: 310k tokens planned');
  await expect(after).toHaveAttribute('data-over', 'false');
  // Adding up is the server's job: a different choice leaves what is already planned as it was.
  await page.getByTestId(ids.endDestination).first().selectOption('stay');
  await expect(after).toHaveText('Sprint 25: 310k tokens planned');
});

for (const [name, items] of [
  ['SomethingUnfinished', rollover.items],
  ['NothingUnfinished', []],
] as const) {
  test(`CloseSprint_WhenTokenSprintStillRunsWith${name}_ShouldNameNoBurndown`, async ({
    mount,
    page,
  }) => {
    await open(mount, page, { endsEarly: true, items: [...items] });

    const note = page.getByTestId(ids.endEarly);
    await expect(note).toContainText('Closing it now moves its end date to today.');
    await expect(note).not.toContainText('burndown');
  });
}

test('CloseSprint_WhenNothingInTheNextSprintIsEstimated_ShouldNotSayZero', async ({
  mount,
  page,
}) => {
  await open(mount, page, { nextSprintTokens: { total: 0, left: 0, unestimated: 3 } });

  await expect(page.getByTestId(ids.endAfter)).toHaveText('Sprint 25: ? tokens planned');
});
