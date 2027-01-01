import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { retrosTestIds } from '../../retros/testIds';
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

test('LeadTimeRule_WhenWeeksOnAPhone_ShouldKeepItsLabelsApart', async ({ mount, page }) => {
  await stubProjects(page, false);
  await routeInspectionMetrics(page, stubWeeks());
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/inspection?view=leadtime' },
  });

  const drawing = page.getByTestId(ids.leadTimeRuleDrawing);
  await expect(drawing).toBeVisible();
  const labels = await drawing.locator('span:not(:has(*))').evaluateAll((elements) =>
    elements
      .filter((e) => (e.textContent ?? '').trim() !== '')
      .map((e) => {
        const { left, right, top, bottom } = e.getBoundingClientRect();
        return { text: e.textContent, left, right, top, bottom };
      }),
  );
  // Five segments, four ticks and the bracket: the collector found them all.
  expect(labels).toHaveLength(10);
  const clashes = labels.flatMap((a, i) =>
    labels
      .slice(i + 1)
      .filter((b) => a.left < b.right && b.left < a.right && a.top < b.bottom && b.top < a.bottom)
      .map((b) => `${a.text} / ${b.text}`),
  );
  expect(clashes).toEqual([]);
  // It scrolls in its own box: the page stays the window's width.
  expect(
    await drawing.evaluate((e) => e.parentElement!.scrollWidth - e.parentElement!.clientWidth),
  ).toBeGreaterThan(0);
  expect(
    await page.getByTestId(ids.page).evaluate((e) => e.scrollWidth - e.clientWidth),
  ).toBeLessThanOrEqual(0);
});

test('LeadTimeCutTable_WhenALongTitleOnAPhone_ShouldStillShowAWeek', async ({ mount, page }) => {
  const title = 'Checkout rebuild with saved cards, wallets and local taxes';
  await stubProjects(page, false);
  const view = stubManyWeeks(13);
  await routeInspectionMetrics(page, {
    ...view,
    cuts: view.cuts!.map((row) => ({ ...row, label: title })),
  });
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/inspection?view=leadtime&cut=feature' },
  });

  const row = page.getByTestId(ids.cutRow).first();
  const name = row.getByTestId(ids.cutName);
  await expect(name).toBeVisible();
  const panel = (await page.getByTestId(ids.cutTable).boundingBox())!;
  const cell = (await row.locator('td').first().boundingBox())!;
  expect(cell.width).toBeLessThanOrEqual(panel.width * 0.4 + 1);
  const week = (await row.getByTestId(ids.cutCell).first().boundingBox())!;
  expect(week.x).toBeGreaterThanOrEqual(cell.x + cell.width - 1);
  expect(week.x + week.width).toBeLessThanOrEqual(panel.x + panel.width);
  expect(
    await name.evaluate((e) => [getComputedStyle(e).textOverflow, e.scrollWidth > e.clientWidth]),
  ).toEqual(['ellipsis', true]);
  await expect(name).toHaveAttribute('tabindex', '0');
  await name.focus();
  await expect(page.getByTestId(retrosTestIds.retroTipBubble)).toContainText(title);
});
