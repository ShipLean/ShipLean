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
  stubManyWeeks,
  stubNoWeeks,
  stubWeeks,
} from './stubInspectionMetrics';

const PERIOD = '00000004-0000-4000-8001-000000000023';

/** Every address of the section, and the root each draws. */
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

/** Mounts the page once per screen and gives what each said. */
async function everyScreen(
  page: Page,
  mount: (query: string) => Promise<{ unmount(): Promise<void> }>,
  answer: (query: string) => InspectionMetricsViewDto,
) {
  const said = new Map<string, string[]>();
  for (const [query, root] of SCREENS) {
    await routeInspectionMetrics(page, answer(query));
    const component = await mount(query);
    await expect(page.getByTestId(root)).toBeAttached();
    said.set(query, await saidBy(page));
    await component.unmount();
  }
  return said;
}

const answerFor = (query: string, view: InspectionMetricsViewDto): InspectionMetricsViewDto => {
  if (query.includes('tab=features'))
    return { ...view, periodDetail: { ...view.periodDetail!, selected: null } };
  return view;
};

const speaksOfSprints = (lines: readonly string[]) => lines.filter((line) => /sprint/i.test(line));

test('Inspection_WhenCadenceIsWeeks_ShouldSayNoSprint', async ({ mount, page }) => {
  test.slow();
  await page.setViewportSize({ width: 1440, height: 900 });
  await stubProjects(page, false);
  const fixtureCuts = stubCut('feature').cuts;
  const said = await everyScreen(
    page,
    (query) =>
      mount(<AppRoutes />, {
        hooksConfig: { fullWindow: true, route: `/p/SHIP/inspection?${query}` },
      }),
    (query) => {
      const view = stubWeeks({ coverage: { tasks: 5, withCommitTime: 1, percent: 20 } });
      return query.includes('cut=feature')
        ? { ...view, cut: 'feature', cuts: fixtureCuts }
        : answerFor(query, view);
    },
  );

  for (const [query, lines] of said) {
    expect(speaksOfSprints(lines), query).toEqual([]);
    // The reply really was weeks, and the collector read the screen.
    expect(
      lines.some((line) => /week/i.test(line)),
      query,
    ).toBe(true);
  }
  const all = [...said.values()].flat();
  for (const words of [
    'Last 6 weeks',
    'All weeks',
    'Lead time by week',
    'Against the week before',
    'Week',
    'Escaping bugs by week',
    'Tokens per task by week',
    'Escaping bugs per week by severity',
    'Mean tokens per task per week',
    'Mean lead time per week with one dot per task, over 4 weeks',
    ' · so far',
  ])
    expect(all.join('\n')).toContain(words);
});

test('Inspection_WhenCadenceIsSprints_ShouldBeUnchanged', async ({ mount, page }) => {
  test.slow();
  await page.setViewportSize({ width: 1440, height: 900 });
  // The words follow the reply, not the setting: sprints are what this one counts.
  await stubProjects(page, false);
  const cuts = stubCut('feature').cuts;
  const said = await everyScreen(
    page,
    (query) =>
      mount(<AppRoutes />, {
        hooksConfig: { fullWindow: true, route: `/p/SHIP/inspection?${query}` },
      }),
    (query) => {
      const view = stubLowCoverage();
      return query.includes('cut=feature')
        ? { ...view, cut: 'feature', cuts }
        : answerFor(query, view);
    },
  );

  // The same collector finds the sprint words, so its silence about weeks means something.
  for (const [query, lines] of said) {
    expect(speaksOfSprints(lines).length, query).toBeGreaterThan(0);
  }
  const all = [...said.values()].flat();
  for (const words of [
    'Last 6 sprints',
    'All sprints',
    'Lead time by sprint',
    'Against the sprint before',
    'Sprint',
    'Escaping bugs by sprint',
    'Tokens per task by sprint',
    'Escaping bugs per period by severity',
    'Mean tokens per task per period',
    'Mean lead time per sprint with one dot per task, over 4 sprints',
  ])
    expect(all.join('\n')).toContain(words);
  const period = said.get(`view=period&p=${PERIOD}`)!.join('\n');
  expect(period).toContain('The sprint');
  const features = said.get(`view=period&p=${PERIOD}&tab=features`)!.join(' ');
  expect(features).toContain("Features don't belong to sprints.");
});

test('PeriodView_WhenTheRunningWeekIsOpen_ShouldReadSoFar', async ({ mount, page }) => {
  await stubProjects(page, false);
  const view = stubWeeks();
  await routeInspectionMetrics(page, {
    ...view,
    periodDetail: { ...view.periodDetail!, inProgress: true, tasks: [], selected: null },
  });
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: `/p/SHIP/inspection?view=period&p=${PERIOD}` },
  });

  await expect(page.getByTestId(ids.periodHeader)).toContainText('· so far');
  await expect(page.getByTestId(ids.periodHeader)).not.toContainText('still running');
  await expect(page.getByTestId(ids.taskRows)).toContainText('No tasks ended in this week yet');
});

test('PeriodView_WhenNoWeekIsChosen_ShouldOfferTheLastFinishedOne', async ({ mount, page }) => {
  await stubProjects(page, false);
  await routeInspectionMetrics(page, stubWeeks({ periodDetail: null }));
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/inspection?view=period' },
  });

  await expect(page.getByTestId(ids.period)).toContainText('No week chosen');
  await expect(page.getByTestId(ids.period)).toContainText('Open the week of 5 Oct');
});

for (const [view, root] of [
  ['overview', ids.overview],
  ['leadtime', ids.leadTime],
  ['quality', ids.quality],
  ['cost', ids.cost],
  ['period', ids.period],
] as const) {
  test(`Inspection_WhenNoWorkHasEnded_${view}_ShouldSaySoAndNotNoBugs`, async ({ mount, page }) => {
    await stubProjects(page, false);
    await routeInspectionMetrics(page, stubNoWeeks());
    await mount(<AppRoutes />, {
      hooksConfig: { fullWindow: true, route: `/p/SHIP/inspection?view=${view}` },
    });

    await expect(page.getByTestId(root)).toBeVisible();
    await expect(page.getByTestId(ids.noWork)).toContainText('No finished work yet');
    await expect(page.getByTestId(ids.qualityCard)).toHaveCount(0);
    await expect(page.getByTestId(ids.costCardPerTask)).toHaveCount(0);
    await expect(page.getByTestId(ids.chart)).toHaveCount(0);
    expect(speaksOfSprints(await saidBy(page))).toEqual([]);
  });
}

test('Inspection_WhenTheLastFinishedWeekHasNoTasks_ShouldShowDashes', async ({ mount, page }) => {
  await stubProjects(page, false);
  const view = stubWeeks();
  const finished = view.headline.finished!;
  await routeInspectionMetrics(page, {
    ...view,
    headline: {
      ...view.headline,
      finished: {
        ...finished,
        leadTime: {
          ...finished.leadTime,
          tasks: 0,
          meanHours: null,
          meanLabel: null,
          changePctVsPrevious: null,
        },
      },
    },
  });
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/p/SHIP/inspection' } });

  await expect(page.getByTestId(ids.overviewLeadCardValue)).toHaveText('—');
  await expect(page.getByTestId(ids.overviewLeadCard)).toContainText(
    'mean, the week of 5 Oct · 0 tasks',
  );
  await expect(page.getByTestId(ids.overviewLeadCardChange)).toHaveCount(0);
});

test('Inspection_WhenTheQuarterLeavesOutTheRunningWeek_ShouldCountOnlyFinishedWeeks', async ({
  mount,
  page,
}) => {
  await stubProjects(page, false);
  const view = stubWeeks();
  // A week over the quarter's end belongs to the next quarter, so this quarter shows none still running.
  const periods = view.periods.filter((period) => !period.inProgress).slice(-1);
  await routeInspectionMetrics(page, {
    ...view,
    range: 'quarter',
    periods,
    quarters: [{ ...view.quarters[1], periodIds: [periods[0].id] }],
  });
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/inspection?view=leadtime&range=quarter' },
  });

  await expect(page.getByTestId(ids.chartBar)).toHaveCount(1);
  await expect(page.getByTestId(ids.chartSoFar)).toHaveCount(0);
  await expect(page.getByTestId(ids.quarterRow)).toContainText('the 1 week in the quarter');
  await expect(page.getByTestId(ids.chart).getByRole('img')).toHaveAttribute(
    'aria-label',
    'Mean lead time per week with one dot per task, over 1 week',
  );
});

/** How far the Inspection page's contents reach past its own width. */
const widthBeyond = (page: Page) =>
  page.getByTestId(ids.page).evaluate((root) => root.scrollWidth - root.clientWidth);

/** The label boxes, left to right, that run into the one before them. */
const overlapping = (boxes: { x: number; width: number }[]) =>
  boxes.filter((box, i) => i > 0 && box.x < boxes[i - 1].x + boxes[i - 1].width);

async function boxesOf(selector: ReturnType<Page['locator']>) {
  return selector.evaluateAll((elements) =>
    elements
      .map((element) => element.getBoundingClientRect())
      .map(({ x, width }) => ({ x, width }))
      .sort((a, b) => a.x - b.x),
  );
}

test('LeadTimeChart_WhenTenYearsOfWeeks_ShouldThinItsLabels', async ({ mount, page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await stubProjects(page, false);
  await routeInspectionMetrics(page, stubManyWeeks(520));
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/inspection?view=leadtime&range=all' },
  });

  const chart = page.getByTestId(ids.chart);
  await expect(page.getByTestId(ids.chartBar)).toHaveCount(520);
  // The row of week names, then the row of quarters.
  // The split's table scrolls on its own: the page and its chart keep the window's width.
  expect(await widthBeyond(page)).toBeLessThanOrEqual(0);
  expect((await chart.boundingBox())!.width).toBeLessThan(1440);
  const names = await boxesOf(chart.locator('text').filter({ hasText: /^\d+ Sep$/ }));
  expect(names.length).toBeGreaterThan(5);
  expect(names.length).toBeLessThan(40);
  expect(overlapping(names)).toEqual([]);
  const quarters = await boxesOf(chart.locator('text').filter({ hasText: /^Q\d \d{4}$/ }));
  expect(quarters.length).toBeGreaterThan(3);
  expect(overlapping(quarters)).toEqual([]);
  await expect(page.getByTestId(ids.chartDotLabel)).toHaveCount(0);
  // Columns this narrow draw no means: they are in each bar's tooltip.
  await expect(chart.locator('text').filter({ hasText: /days$/ })).toHaveCount(0);
  await expect(page.getByTestId(ids.chartSoFar)).toHaveText('so far');
  // Nothing has a negative size.
  expect(
    await chart
      .locator('rect')
      .evaluateAll((rects) => rects.filter((r) => Number(r.getAttribute('width')) <= 0).length),
  ).toBe(0);
});

for (const [view, chartId] of [
  ['quality', ids.qualityChart],
  ['cost', ids.costChart],
] as const) {
  test(`Inspection_WhenTenYearsOfWeeks_${view}_ShouldFitItsChart`, async ({ mount, page }) => {
    await page.setViewportSize({ width: 1440, height: 900 });
    await stubProjects(page, false);
    await routeInspectionMetrics(page, stubManyWeeks(520));
    await mount(<AppRoutes />, {
      hooksConfig: { fullWindow: true, route: `/p/SHIP/inspection?view=${view}&range=all` },
    });

    const chart = page.getByTestId(chartId);
    await expect(chart).toBeVisible();
    expect(await chart.evaluate((el) => el.scrollWidth - el.clientWidth)).toBeLessThanOrEqual(0);
    const names = await boxesOf(page.getByTestId(ids.chartAxisName));
    expect(names.length).toBeGreaterThan(5);
    expect(overlapping(names)).toEqual([]);
    // No value fits a column this narrow: each bar's tooltip has it.
    await expect(chart.locator('b')).toHaveCount(0);
    // A day and month could be any of ten years, so the axis names quarters.
    await expect(page.getByTestId(ids.chartAxisName).first()).toHaveText(/^Q\d \d{4}$/);
  });
}

test('Inspection_WhenTenYearsOfWeeks_overview_ShouldKeepItsCardsBarsInside', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await stubProjects(page, false);
  await routeInspectionMetrics(page, stubManyWeeks(520));
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/inspection?range=all' },
  });

  for (const card of [ids.overviewLeadCard, ids.overviewQualityCard, ids.overviewTokensCard]) {
    await expect(page.getByTestId(card)).toBeVisible();
    expect(
      await page.getByTestId(card).evaluate((el) => el.scrollWidth - el.clientWidth),
      card,
    ).toBeLessThanOrEqual(0);
  }
});

test('LeadTimeCutTable_WhenManyWeeks_ShouldKeepTheRowNamesInView', async ({ mount, page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await stubProjects(page, false);
  await routeInspectionMetrics(page, stubManyWeeks(60));
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/inspection?view=leadtime&cut=feature' },
  });

  const name = page.getByTestId(ids.cutRow).first().locator('td').first();
  await expect(name).toBeVisible();
  const before = (await name.boundingBox())!.x;
  const scrolled = await name.evaluate((td) => {
    const scroller = td.closest('table')!.parentElement!;
    scroller.scrollLeft = 2000;
    return scroller.scrollLeft;
  });
  // It really scrolled inside its panel, so a name that stayed put did so by being pinned.
  expect(scrolled).toBeGreaterThan(500);
  expect(await widthBeyond(page)).toBeLessThanOrEqual(0);
  expect((await name.boundingBox())!.x).toBeCloseTo(before, 0);
});

// 49 weeks at 1440 px are columns too narrow for a dashed box; 4 weeks are wide enough for it.
for (const [name, view, hatched] of [
  ['Narrow', stubManyWeeks(49), true],
  ['Wide', stubWeeks(), false],
] as const) {
  test(`QualityChart_When${name}Weeks_ShouldTellFoundBeforeReleaseFromEverySeverity`, async ({
    mount,
    page,
  }) => {
    await page.setViewportSize({ width: 1440, height: 900 });
    await stubProjects(page, false);
    await routeInspectionMetrics(page, view);
    await mount(<AppRoutes />, {
      hooksConfig: { fullWindow: true, route: '/p/SHIP/inspection?view=quality' },
    });

    const segments = page.getByTestId(ids.qualityChartSegment);
    const found = segments.and(page.locator('[data-sev="foundBeforeRelease"]')).first();
    await expect(found).toBeAttached();
    const look = (element: Element) => {
      const style = getComputedStyle(element);
      return {
        image: style.backgroundImage,
        border: style.borderTopWidth === '0px' ? 'none' : style.borderTopStyle,
      };
    };
    const mark = await found.evaluate(look);
    expect(mark.image.includes('repeating-linear-gradient')).toBe(hatched);
    expect(mark.border).toBe(hatched ? 'none' : 'dashed');
    // The legend shows the mark the bars do, and no severity has stripes.
    expect(await page.getByTestId(ids.qualityLegendFound).evaluate(look)).toEqual(mark);
    const severities = await segments
      .and(page.locator(':not([data-sev="foundBeforeRelease"])'))
      .evaluateAll((all) => all.map((e) => getComputedStyle(e).backgroundImage));
    expect(severities.length).toBeGreaterThan(0);
    expect(new Set(severities)).toEqual(new Set(['none']));
  });
}

test('Inspection_WhenCadenceIsWeeks_ShouldNameAWeekInASentence', async ({ mount, page }) => {
  await stubProjects(page, false);
  await routeInspectionMetrics(page, stubWeeks());
  const component = await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/inspection' },
  });

  await expect(page.getByTestId(ids.overviewLeadCard)).toContainText('mean, the week of 5 Oct');
  await expect(page.getByTestId(ids.overviewQualityCard)).toContainText('in the week of 5 Oct');
  await expect(page.getByTestId(ids.overviewTokensCard)).toContainText('mean, the week of 5 Oct');
  await component.unmount();

  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/inspection?view=cost' },
  });
  await expect(page.getByTestId(ids.costCardPerTask)).toContainText('mean, the week of 5 Oct');
  await expect(page.getByTestId(ids.costCardPerMergedPr)).toContainText('in the week of 5 Oct');
  await expect(page.getByTestId(ids.costCardWithRuns)).toContainText('in the week of 5 Oct');
});

// Last quarter, when measured work began in this one: weeks exist, none of them in the range.
for (const [view, card, gone] of [
  ['quality', ids.qualityCard, [ids.qualityChart, ids.qualityPeriodRows, ids.qualityBugRows]],
  ['cost', ids.costCardPerTask, [ids.costChart, ids.costPeriodRows, ids.costMostTokensRows]],
] as const) {
  test(`Inspection_WhenTheRangeHasNoWeeks_${view}_ShouldSaySo`, async ({ mount, page }) => {
    await stubProjects(page, false);
    const weeks = stubWeeks();
    await routeInspectionMetrics(page, {
      ...stubNoWeeks(),
      range: 'lastQuarter',
      headline: weeks.headline,
    });
    await mount(<AppRoutes />, {
      hooksConfig: {
        fullWindow: true,
        route: `/p/SHIP/inspection?view=${view}&range=lastQuarter`,
      },
    });

    await expect(page.getByTestId(ids.noWeeksInRange)).toHaveText('No weeks in this range');
    await expect(page.getByTestId(ids.rangePicker)).toBeVisible();
    await expect(page.getByTestId(card).first()).toBeVisible();
    for (const testId of gone) await expect(page.getByTestId(testId)).toHaveCount(0);
    await expect(page.getByText('No bugs were filed')).toHaveCount(0);
  });
}

for (const [name, view, stop] of [
  ['Narrow', stubManyWeeks(60), '-1'],
  ['Wide', stubWeeks(), '0'],
] as const) {
  test(`LeadTimeChart_When${name}Weeks_ShouldSetItsDotsTabStops`, async ({ mount, page }) => {
    await page.setViewportSize({ width: 1440, height: 900 });
    await stubProjects(page, false);
    await routeInspectionMetrics(page, view);
    await mount(<AppRoutes />, {
      hooksConfig: { fullWindow: true, route: '/p/SHIP/inspection?view=leadtime' },
    });

    await expect(page.getByTestId(ids.chartDot).first()).toBeAttached();
    const stops = await page
      .getByTestId(ids.chartDot)
      .evaluateAll((dots) => dots.map((dot) => dot.getAttribute('tabindex')));
    expect(new Set(stops)).toEqual(new Set([stop]));
    await expect(page.getByTestId(ids.chartBar).first()).toHaveAttribute('tabindex', '0');
  });
}

// At 1440 px these counts put a labelled week's centre within a few px of the chart's left edge.
for (const count of [90, 400, 520]) {
  test(`CostChart_When${count}Weeks_ShouldKeepItsFirstLabelInside`, async ({ mount, page }) => {
    await page.setViewportSize({ width: 1440, height: 900 });
    await stubProjects(page, false);
    await routeInspectionMetrics(page, stubManyWeeks(count));
    await mount(<AppRoutes />, {
      hooksConfig: { fullWindow: true, route: '/p/SHIP/inspection?view=cost&range=all' },
    });

    const chart = page.getByTestId(ids.costChart);
    await expect(chart).toBeVisible();
    const names = await boxesOf(page.getByTestId(ids.chartAxisName));
    expect(names.length).toBeGreaterThan(3);
    // The label's whole column of text: its two lines are centred on each other.
    const lefts = await page
      .getByTestId(ids.chartAxisName)
      .evaluateAll((all) =>
        all.flatMap((e) =>
          [...e.parentElement!.children].map((line) => line.getBoundingClientRect().left),
        ),
      );
    expect(Math.min(...lefts)).toBeGreaterThanOrEqual((await chart.boundingBox())!.x - 0.5);
  });
}
