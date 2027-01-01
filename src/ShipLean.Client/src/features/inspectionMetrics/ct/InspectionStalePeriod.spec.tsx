import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { AppRoutes } from '../../../AppRoutes';
import { inspectionMetricsTestIds as ids } from '../testIds';
import { stubProjects } from './inspectionPage';
import { stubView, stubWeeks, weekId } from './stubInspectionMetrics';

const SPRINT = '00000004-0000-4000-8001-000000000023';
const WEEK = weekId(739900);

/** Refuses any period, as the server does one the project doesn't have, and answers without one. */
async function refusePeriods(page: Page, weeks: boolean) {
  const reads: string[] = [];
  await page.route('**/api/projects/*/inspection-metrics*', (route) => {
    const url = new URL(route.request().url());
    reads.push(url.search);
    return url.searchParams.has('period')
      ? route.fulfill({ status: 400, json: { error: 'x', code: 'validation' } })
      : route.fulfill({
          json: weeks ? stubWeeks({ periodDetail: null }) : { ...stubView(), periodDetail: null },
        });
  });
  return reads;
}

/** Records whether the error state was ever on the page, however briefly. */
const watchForError = (page: Page) =>
  page.evaluate((id) => {
    const seen = window as unknown as { sawError: boolean };
    seen.sawError = false;
    new MutationObserver(() => {
      if (document.querySelector(`[data-testid="${id}"]`) !== null) seen.sawError = true;
    }).observe(document.body, { childList: true, subtree: true });
  }, ids.error);
const sawError = (page: Page) =>
  page.evaluate(() => (window as unknown as { sawError: boolean }).sawError);

const address = (page: Page) => page.getByTestId(ids.viewTab).first().getAttribute('href');

for (const [name, sprintsEnabled, period] of [
  ['ASprintIdAndSprintsOff', false, SPRINT],
  ['AWeekOutsideTheListAndSprintsOff', false, WEEK],
  ['AWeekIdAndSprintsOn', true, WEEK],
] as const) {
  test(`InspectionMetricsPage_When${name}_ShouldDropItAndOpenWithoutAnError`, async ({
    mount,
    page,
  }) => {
    await stubProjects(page, sprintsEnabled);
    const reads = await refusePeriods(page, !sprintsEnabled);
    await watchForError(page);
    await mount(<AppRoutes />, {
      hooksConfig: {
        fullWindow: true,
        route: `/p/SHIP/inspection?view=period&range=all&p=${period}&select=SHIP-1`,
      },
    });

    await expect(page.getByTestId(ids.period)).toContainText(
      sprintsEnabled ? 'No sprint chosen' : 'No week chosen',
    );
    expect(reads).toEqual([
      `?range=all&cut=none&period=${period}&select=SHIP-1`,
      '?range=all&cut=none',
    ]);
    expect(await sawError(page)).toBe(false);
    // The address keeps the range and the view and has lost the id.
    await expect(page.getByTestId(ids.periodBack)).toBeVisible();
    expect(await address(page)).toBe('/p/SHIP/inspection?range=all');
  });
}

test('InspectionMetricsPage_WhenTheListIsStillLoading_ShouldWaitAndThenDecideByIt', async ({
  mount,
  page,
}) => {
  // What this browser remembers says sprints are off; the list, when it arrives, says they are on.
  await page.evaluate(() => localStorage.setItem('shiplean.sprints.SHIP', 'off'));
  const projects = await stubProjects(page, true, true);
  const reads = await refusePeriods(page, false);
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/inspection?view=period&p=gone' },
  });

  await expect.poll(() => reads.length).toBe(1);
  await expect(page.getByTestId(ids.loading)).toBeVisible();
  await expect(page.getByTestId(ids.error)).toHaveCount(0);

  projects.release();
  await expect(page.getByTestId(ids.error)).toContainText('This sprint is not in the project');
  expect(reads).toHaveLength(1);
});

test('InspectionMetricsPage_WhenTheProjectListFails_ShouldNotCallThePeriodASprint', async ({
  mount,
  page,
}) => {
  await stubProjects(page, false);
  await page.route('**/api/projects', (route) =>
    route.fulfill({ status: 500, json: { error: 'x', code: 'internal_error' } }),
  );
  await refusePeriods(page, true);
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: `/p/SHIP/inspection?view=period&p=${WEEK}` },
  });

  await expect(page.getByTestId(ids.error)).toContainText('This period is not in the project', {
    timeout: 20_000,
  });
  await expect(page.getByTestId(ids.error)).not.toContainText('sprint');
});
