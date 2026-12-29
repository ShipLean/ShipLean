import { expect, test } from '@playwright/experimental-ct-react';
import type { Locator } from 'playwright';
import { AppRoutes } from '../../../../AppRoutes';
import { estimateTestIds } from '../../../../components/estimate/testIds';
import { TOKEN_SAMPLES } from '../../../../components/estimate/ct/tokenSamples';
import {
  SPRINT_24,
  sprintItems,
  stubSprintBacklog,
  sprintsWithGoals,
} from '../../../../pages/screenshots/fixtures/sprints';
import { stubShell } from '../../../../pages/screenshots/shellStub';
import { sprintHeaderTestIds } from '../../../sprintHeader/testIds';
import { sprintsTestIds as ids } from '../../testIds';

// The sprint's Backlog on a phone in a project that estimates in tokens (SHIP-177). Runs in the CT phone project.

const route = `/p/SHIP/sprints/${SPRINT_24}/backlog`;

/** Whatever in the figures' row is wider than its box, and the tiles' heights (one when they are even). */
const figures = (row: Locator) =>
  row.evaluate((root) => ({
    cut: [...root.querySelectorAll('*')]
      .filter((e) => e.clientWidth > 0 && e.scrollWidth > e.clientWidth)
      .map((e) => e.textContent),
    heights: [...new Set([...root.children].map((tile) => tile.getBoundingClientRect().height))],
  }));

for (const theme of ['light', 'dark'] as const) {
  test(`SprintBacklog_WhenTokenProjectOnPhone_ShouldShowTotalsAndMarks (${theme})`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: theme });
    await stubShell(page, { sprints: sprintsWithGoals, project: { estimateUnit: 'tokens' } });
    await stubSprintBacklog(page);
    await page.route(`**/api/sprints/${SPRINT_24}/metrics`, (r) =>
      r.fulfill({
        json: {
          sprintId: SPRINT_24,
          committed: 0,
          completed: 0,
          remaining: 0,
          burndown: [],
          workingDays: ['2026-10-19'],
          tokens: { total: 470_000, left: 150_000, unestimated: 1 },
        },
      }),
    );
    const samples = Object.values(TOKEN_SAMPLES);
    await page.route('**/api/projects/p1/work-items', (r) =>
      r.fulfill({
        json: sprintItems.map((item, index) => ({
          ...item,
          points: null,
          tokens: samples[index % samples.length],
        })),
      }),
    );
    await mount(<AppRoutes />, { hooksConfig: { route } });

    await expect(page.getByTestId(ids.kpiCommitted)).toHaveText('470k +1?');
    await expect(page.getByTestId(ids.kpiRemaining)).toHaveText('150k');
    await expect(page.getByTestId(ids.kpiCompleted)).toHaveText(/^\d+\/ \d+$/);
    const row = page.getByTestId(ids.kpiRow);
    await expect(row).toContainText('Closed tasks');
    await expect(row.getByText('+1?')).toBeVisible();
    expect(await figures(row)).toEqual({ cut: [], heights: [expect.any(Number)] });
    await expect(
      page.getByTestId(ids.storyRow).first().getByTestId(estimateTestIds.mark),
    ).toBeVisible();
    await expect(
      page.getByTestId(ids.taskRow).first().getByTestId(estimateTestIds.mark),
    ).toBeVisible();
    await expect(page.getByTestId(ids.listPoints)).not.toContainText('pts');
    await expect(page.getByTestId(ids.glanceReady)).toBeVisible();
    await expect(page.getByTestId(ids.pointsBar)).toHaveCount(0);
    await expect(page.getByTestId(ids.burndown)).toHaveCount(0);
    await expect(page.getByTestId(sprintHeaderTestIds.tabBacklog)).toBeVisible();
    await expect(page.getByTestId(sprintHeaderTestIds.tabCapacity)).toHaveCount(0);
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(
      390,
    );
  });
}

for (const width of [390, 320]) {
  test(`SprintBacklog_WhenManyAreUnestimatedAt${width}_ShouldShowTheCountWhole`, async ({
    mount,
    page,
  }) => {
    await page.setViewportSize({ width, height: 844 });
    await stubShell(page, { sprints: sprintsWithGoals, project: { estimateUnit: 'tokens' } });
    await stubSprintBacklog(page);
    await page.route(`**/api/sprints/${SPRINT_24}/metrics`, (r) =>
      r.fulfill({
        json: {
          sprintId: SPRINT_24,
          committed: 0,
          completed: 0,
          remaining: 0,
          burndown: [],
          workingDays: ['2026-10-19'],
          tokens: { total: 45_000, left: 45_000, unestimated: 12 },
        },
      }),
    );
    await mount(<AppRoutes />, { hooksConfig: { route } });

    const row = page.getByTestId(ids.kpiRow);
    await expect(row.getByText('+12?')).toBeVisible();
    expect(await figures(row)).toEqual({ cut: [], heights: [expect.any(Number)] });
  });
}

test('SprintBacklog_WhenNothingIsEstimated_ShouldNotSayZero', async ({ mount, page }) => {
  await stubShell(page, { sprints: sprintsWithGoals, project: { estimateUnit: 'tokens' } });
  await stubSprintBacklog(page);
  await page.route(`**/api/sprints/${SPRINT_24}/metrics`, (r) =>
    r.fulfill({
      json: {
        sprintId: SPRINT_24,
        committed: 0,
        completed: 0,
        remaining: 0,
        burndown: [],
        workingDays: ['2026-10-19'],
        tokens: { total: 0, left: 0, unestimated: 12 },
      },
    }),
  );
  await mount(<AppRoutes />, { hooksConfig: { route } });

  await expect(page.getByTestId(ids.kpiCommitted)).toContainText('?');
  await expect(page.getByTestId(ids.kpiCommitted)).not.toContainText('0');
  await expect(page.getByTestId(ids.kpiRemaining)).toHaveText('?');
});

// Three digits each: the number of all tasks is written small, as a points project writes its capacity.
test('SprintBacklog_WhenOverAHundredTasksAreClosed_ShouldShowTheCountWhole', async ({
  mount,
  page,
}) => {
  await stubShell(page, { sprints: sprintsWithGoals, project: { estimateUnit: 'tokens' } });
  await stubSprintBacklog(page);
  await page.route(`**/api/sprints/${SPRINT_24}/metrics`, (r) =>
    r.fulfill({
      json: {
        sprintId: SPRINT_24,
        committed: 0,
        completed: 0,
        remaining: 0,
        burndown: [],
        workingDays: ['2026-10-19'],
        tokens: { total: 470_000, left: 150_000, unestimated: 0 },
      },
    }),
  );
  const task = sprintItems.find((item) => item.type.id === 'task')!;
  await page.route('**/api/projects/p1/work-items', (r) =>
    r.fulfill({
      json: Array.from({ length: 134 }, (_, index) => ({
        ...task,
        id: `loose-${index}`,
        key: `SHIP-${9000 + index}`,
        parent: null,
        points: null,
        state: { ...task.state, category: index < 112 ? 'completed' : 'proposed' },
        tokens: TOKEN_SAMPLES.own,
      })),
    }),
  );
  await mount(<AppRoutes />, { hooksConfig: { route } });

  await expect(page.getByTestId(ids.kpiCompleted)).toHaveText('112/ 134');
  expect(await figures(page.getByTestId(ids.kpiRow))).toEqual({
    cut: [],
    heights: [expect.any(Number)],
  });
});
