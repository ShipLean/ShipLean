import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { inspectionMetricsTestIds as ids } from '../testIds';
import { stubProjects } from './inspectionPage';
import { routeInspectionMetrics, stubManyWeeks, stubWeeks } from './stubInspectionMetrics';

/** The labels, left to right, that run into the one before them. */
const overlapping = (boxes: { x: number; width: number }[]) =>
  [...boxes]
    .sort((a, b) => a.x - b.x)
    .filter((box, i, all) => i > 0 && box.x < all[i - 1].x + all[i - 1].width);

for (const [name, view] of [
  ['SixWeeks', stubWeeks()],
  ['TenYearsOfWeeks', stubManyWeeks(520)],
] as const) {
  test(`LeadTimeChart_When${name}OnAPhone_ShouldKeepItsLabelsApart`, async ({ mount, page }) => {
    await stubProjects(page, false);
    await routeInspectionMetrics(page, view);
    await mount(<AppRoutes />, {
      hooksConfig: { fullWindow: true, route: '/p/SHIP/inspection?view=leadtime' },
    });

    const chart = page.getByTestId(ids.chart);
    await expect(chart).toBeVisible();
    // Inside the window, not stretched by the table under it.
    expect((await chart.boundingBox())!.width).toBeLessThanOrEqual(390);
    const names = await chart
      .locator('text')
      .filter({ hasText: /^\d+ Sep$/ })
      .evaluateAll((elements) =>
        elements.map((e) => e.getBoundingClientRect()).map(({ x, width }) => ({ x, width })),
      );
    expect(names.length).toBeGreaterThan(1);
    expect(overlapping(names)).toEqual([]);
    const edge = (await chart.boundingBox())!;
    const soFar = (await page.getByTestId(ids.chartSoFar).boundingBox())!;
    expect(soFar.x + soFar.width).toBeLessThanOrEqual(edge.x + edge.width + 0.5);
  });
}
