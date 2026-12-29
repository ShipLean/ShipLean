import { expect, test } from '@playwright/experimental-ct-react';
import { componentTestIds } from '../../../components/testIds';
import { ToastHost } from '../../../components/ToastHost';
import { dragRow } from '../ct/dragRow';
import { PROJECT } from '../ct/fixtures';
import { stubBacklog } from '../ct/stubApi';
import { backlogTestIds as ids } from '../testIds';
import { PlanningMode } from './PlanningMode';
import { SECTION_TOTALS, tokenPlanningView } from './tokenPlanningView';

const route = { hooksConfig: { route: '/p/SHIP/backlogs/stories?mode=planning' } };
// A forecast that was left on, from before the project switched.
const saved = { collapsedSections: [], forecast: true };

test('sectionTotal_noCapacity', async ({ mount, page }) => {
  await stubBacklog(page, tokenPlanningView(), { saved });
  await mount(<PlanningMode project={PROJECT} />, route);

  await expect(page.getByTestId(ids.planningSectionCount)).toHaveText([
    '1 item · 310k tokens',
    '1 item · 185k tokens',
    '0 items · 0 tokens',
    '3 items · 105k +1? tokens',
  ]);
  await expect(page.getByRole('columnheader', { name: 'Estimate' })).toBeVisible();
  await expect(page.getByRole('columnheader', { name: 'Points' })).toHaveCount(0);
  await expect(page.getByTestId(componentTestIds.capacityBar)).toHaveCount(0);
  await expect(page.getByTestId(ids.planningCommitted)).toHaveCount(0);
  await expect(page.getByTestId(ids.planningFree)).toHaveCount(0);
  await expect(page.getByTestId(ids.planningOver)).toHaveCount(0);
  await expect(page.getByTestId(ids.planningVelocityChip)).toHaveCount(0);
  await expect(page.getByTestId(ids.planningSectionCapacityLink)).toHaveCount(0);
  await expect(page.getByTestId(ids.planningSectionLink)).toHaveCount(3);
});

test('noForecastSwitch_noForecastRequest', async ({ mount, page }) => {
  const asked: string[] = [];
  page.on('request', (request) => {
    const { pathname } = new URL(request.url());
    if (pathname.startsWith('/api/') && /forecast|velocity|capacity/.test(pathname)) {
      asked.push(pathname);
    }
  });
  await stubBacklog(page, tokenPlanningView(), { saved });
  await mount(<PlanningMode project={PROJECT} />, route);
  await expect(page.getByTestId(ids.row)).toHaveCount(5);

  await expect(page.getByTestId(ids.planningForecastToggle)).toHaveCount(0);
  await expect(page.getByTestId(ids.planningForecastLabel)).toHaveCount(0);
  await expect(page.getByTestId(ids.planningForecastLine)).toHaveCount(0);
  await expect(page.getByTestId(ids.planningVelocity)).toHaveCount(0);
  await expect(page.getByTestId(ids.planningOverrideButton)).toHaveCount(0);
  expect(asked).toEqual([]);
});

test('movingARow_readsTheTotalsAgain', async ({ mount, page }) => {
  const server = await stubBacklog(page, tokenPlanningView(), { saved });
  await mount(
    <>
      <PlanningMode project={PROJECT} />
      <ToastHost />
    </>,
    route,
  );
  const counts = page.getByTestId(ids.planningSectionCount);
  await expect(counts.nth(1)).toHaveText('1 item · 185k tokens');

  // What the server answers after the move: not what adding the row's 60k here would give.
  server.setBacklog(
    tokenPlanningView({ ...SECTION_TOTALS, sp25: { total: 999_000, left: 0, unestimated: 0 } }),
  );
  await dragRow(
    page,
    page.getByTestId(ids.row).and(page.locator('[data-key="SHIP-170"]')),
    page.getByTestId(ids.planningSection).nth(1),
  );

  await expect.poll(() => server.patches.length).toBe(1);
  await expect(counts.nth(1)).toContainText('999k tokens');
  await expect(page.getByTestId(componentTestIds.toast)).toHaveText(/SHIP-170 → Sprint 25/);
  await expect(page.getByTestId(ids.sectionPreview)).toHaveCount(0);
  await expect(page.getByTestId(ids.planningOver)).toHaveCount(0);
});
