import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import type { InspectionMetricsViewDto } from '@shiplean/core/api/views';
import { AppRoutes } from '../../../AppRoutes';
import { inspectionMetricsTestIds as ids } from '../testIds';
import { saidBy, stubProjects } from './inspectionPage';
import {
  routeInspectionMetrics,
  stubCut,
  stubLowCoverage,
  stubWeeks,
} from './stubInspectionMetrics';

// The touch layout of every Inspection address for a project of weeks (InspectionWeeks.spec has the desktop one): what
// it says, and that it stays the phone's width.

const PERIOD = '00000004-0000-4000-8001-000000000023';

const SCREENS = [
  ['view=overview', ids.overview],
  ['view=leadtime', ids.leadTime],
  ['view=leadtime&cut=feature', ids.cutTable],
  [`view=period&p=${PERIOD}`, ids.periodHeader],
  [`view=period&p=${PERIOD}&tab=features`, ids.featureRows],
  ['view=quality', ids.qualityPeriodRows],
  ['view=cost', ids.costPeriodRows],
  ['view=json', ids.jsonBody],
] as const;

const answer = (query: string, view: InspectionMetricsViewDto): InspectionMetricsViewDto => {
  if (query.includes('cut=feature'))
    return { ...view, cut: 'feature', cuts: stubCut('feature').cuts };
  if (query.includes('tab=features'))
    return { ...view, periodDetail: { ...view.periodDetail!, selected: null } };
  return view;
};

const speaksOfSprints = (lines: readonly string[]) => lines.filter((line) => /sprint/i.test(line));

/** How far the document and the shell's main region, which scrolls by itself, reach past their own width. */
const sideways = (page: Page) =>
  page.evaluate(() =>
    Math.max(
      ...[document.documentElement, document.querySelector('main')!].map(
        (element) => element.scrollWidth - element.clientWidth,
      ),
    ),
  );

test('Inspection_WhenWeeksOnAPhone_ShouldSayNoSprintAndNotScrollSideways', async ({
  mount,
  page,
}) => {
  test.slow();
  await stubProjects(page, false);
  const visit = async (query: string, root: string, view: InspectionMetricsViewDto) => {
    await routeInspectionMetrics(page, answer(query, view));
    const component = await mount(<AppRoutes />, {
      hooksConfig: { fullWindow: true, route: `/p/SHIP/inspection?${query}` },
    });
    await expect(page.getByTestId(root)).toBeAttached();
    const seen = { said: await saidBy(page), beyond: await sideways(page) };
    await component.unmount();
    return seen;
  };

  // First, the collector finds the word on every one of these screens when the reply counts sprints.
  for (const [query, root] of SCREENS) {
    const { said } = await visit(query, root, stubLowCoverage());
    expect(speaksOfSprints(said).length, query).toBeGreaterThan(0);
  }

  const weeks = stubWeeks({ coverage: { tasks: 5, withCommitTime: 1, percent: 20 } });
  for (const [query, root] of SCREENS) {
    const { said, beyond } = await visit(query, root, weeks);
    expect(speaksOfSprints(said), query).toEqual([]);
    expect(
      said.some((line) => /week/i.test(line)),
      query,
    ).toBe(true);
    expect(beyond, query).toBeLessThanOrEqual(0);
  }
});
