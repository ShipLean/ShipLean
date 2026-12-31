// CT data for Inspection (SHIP-1398). The view model is IMPORTED from the pinned fixture (ViewDtoTests pins it to the C#
// DTO), never copied; each variant is the fixture with only what it needs changed. A view task builds further variants in
// its own spec from stubView, without editing this file.
import type { Page } from 'playwright';
import type {
  InspectionCut,
  InspectionMetricsViewDto,
  LeadTimeEndedBy,
  LeadTimeStatsDto,
} from '@shiplean/core/api/views';
import fixtureJson from '../../../../../ShipLean.TestSupport/DtoFixtures/views/inspection-metrics-view.json' with { type: 'json' };

const fixture = fixtureJson as InspectionMetricsViewDto;

/**
 * The pinned view model with `patch` over its top-level fields (a fresh copy each call). Its split is none (cuts null), as
 * an address with no `cut` asks for; stubCut gives the split tables.
 */
export function stubView(patch: Partial<InspectionMetricsViewDto> = {}): InspectionMetricsViewDto {
  return {
    ...(structuredClone(fixture) as InspectionMetricsViewDto),
    cut: 'none',
    cuts: null,
    ...patch,
  };
}

const noTasks: LeadTimeStatsDto = {
  tasks: 0,
  meanHours: null,
  meanLabel: null,
  meanActiveHours: null,
  meanActiveLabel: null,
  meanBlockedHours: null,
  meanBlockedLabel: null,
  meanReworkHours: null,
  meanReworkLabel: null,
  meanUnresolvedTailHours: null,
  meanUnresolvedTailLabel: null,
  endedAtResolved: 0,
  changePctVsPrevious: null,
};

/** Cost on (CK4): the pinned fixture's tokens per task, with a period before the store kept runs and one with no merged PR. */
export function stubCostOn(): InspectionMetricsViewDto {
  return stubView();
}

/** Agent runs off for the instance or the project: the view model has no cost and the Cost view says so. */
export function stubCostOff(): InspectionMetricsViewDto {
  return stubView({ cost: null });
}

/** Agent runs on but the store cannot total tokens per task (Tempo + Loki): cost unavailable, with the server's note. */
export function stubCostUnavailable(): InspectionMetricsViewDto {
  return stubView({
    cost: {
      available: false,
      note: 'Tokens per task needs the ClickHouse store.',
      periods: [],
      quarters: [],
      range: null,
      headline: { finished: null, soFar: null, quarterToDate: null, lastQuarter: null },
      mostTokens: [],
      byFeature: [],
    },
  });
}

/** One task in five ended at a commit time: the coverage banner shows. */
export function stubLowCoverage(): InspectionMetricsViewDto {
  return stubView({ coverage: { tasks: 5, withCommitTime: 1, percent: 20 } });
}

/** Only the running sprint has started: no finished headline, one period, its tasks only. */
export function stubNoFinishedSprint(): InspectionMetricsViewDto {
  const view = stubView();
  const running = view.periods.filter((period) => period.inProgress);
  const ids = new Set(running.map((period) => period.id));
  return {
    ...view,
    headline: { ...view.headline, finished: null, lastQuarter: null },
    periods: running,
    longest: view.longest.filter((task) => task.periodId !== null && ids.has(task.periodId)),
    periodDetail: null,
  };
}

/** Sprints with no task ending in them: every stat empty, no dots, no longest, nothing left out. */
export function stubNoTasks(): InspectionMetricsViewDto {
  const view = stubView();
  const empty = <T extends { leadTime: LeadTimeStatsDto }>(headline: T | null): T | null =>
    headline === null ? null : { ...headline, leadTime: noTasks };
  return {
    ...view,
    cut: 'none',
    cuts: null,
    coverage: { tasks: 0, withCommitTime: 0, percent: null },
    headline: {
      finished: empty(view.headline.finished),
      soFar: empty(view.headline.soFar),
      quarterToDate: empty(view.headline.quarterToDate),
      lastQuarter: empty(view.headline.lastQuarter),
    },
    periods: view.periods.map((period) => ({ ...period, leadTime: noTasks, dots: [] })),
    quarters: view.quarters.map((quarter) => ({ ...quarter, leadTime: noTasks })),
    longest: [],
    leftOut: [],
    periodDetail: null,
  };
}

/** The split table by Feature (the fixture's rows) or by who (the same cells, one person and one agent). */
export function stubCut(cut: Exclude<InspectionCut, 'none'>): InspectionMetricsViewDto {
  const view = stubView();
  const rows = structuredClone(fixture.cuts) ?? [];
  if (cut === 'feature') return { ...view, cut, cuts: rows };
  const who = [
    { key: 'Priya Shah', label: 'Priya Shah', agent: false },
    { key: 'Claude Code', label: 'Claude Code', agent: true },
  ];
  return {
    ...view,
    cut,
    cuts: rows.map((row, i) => ({ ...row, ...who[i % who.length] })),
  };
}

/** One sprint open with a task selected, every task (and the selected one) ended by `endedBy`. */
export function stubPeriod({ endedBy }: { endedBy: LeadTimeEndedBy }): InspectionMetricsViewDto {
  const view = stubView();
  const detail = view.periodDetail;
  if (detail === null) throw new Error('the pinned fixture has no periodDetail');
  return {
    ...view,
    periodDetail: {
      ...detail,
      tasks: detail.tasks.map((task) => ({ ...task, endedBy })),
      selected:
        detail.selected === null
          ? null
          : { ...detail.selected, task: { ...detail.selected.task, endedBy } },
    },
  };
}

/** One sprint open with nothing selected, for its Features tab (`?tab=features`). */
export function stubFeaturesTab(): InspectionMetricsViewDto {
  const view = stubView();
  const detail = view.periodDetail;
  if (detail === null || detail.features.length === 0)
    throw new Error('the pinned fixture has no period Features');
  return { ...view, periodDetail: { ...detail, selected: null } };
}

/** What the Inspection routes saw: each read's path and query, and each usage POST's path (after usage/) and body. */
export interface InspectionMetricsRequests {
  reads: string[];
  usage: { path: string; body: unknown }[];
}

/**
 * Answers GET …/inspection-metrics with `answer` (a view model, or an error status) and the usage POSTs with 204.
 * Register it after stubProjectApi: Playwright tries the newest route first.
 */
export async function routeInspectionMetrics(
  page: Page,
  answer: InspectionMetricsViewDto | { status: 400 | 404 | 500 } = stubView(),
): Promise<InspectionMetricsRequests> {
  const seen: InspectionMetricsRequests = { reads: [], usage: [] };
  await page.route('**/api/projects/*/inspection-metrics*', (route) => {
    const url = new URL(route.request().url());
    seen.reads.push(url.pathname + url.search);
    if ('status' in answer) {
      const code = { 400: 'validation', 404: 'not_found', 500: 'internal_error' }[answer.status];
      return route.fulfill({ status: answer.status, json: { error: 'x', code } });
    }
    return route.fulfill({ json: answer });
  });
  await page.route('**/api/projects/*/usage/inspection-metrics-*', (route) => {
    const request = route.request();
    const path = new URL(request.url()).pathname.replace(/^.*\/usage\//, '');
    seen.usage.push({ path, body: request.postDataJSON() as unknown });
    return route.fulfill({ status: 204 });
  });
  return seen;
}

/** A week's id as the server makes it: its day number, then zeros. */
export const weekId = (day: number) =>
  `${day.toString(16).padStart(8, '0')}-0000-0000-0000-000000000000`;

/** The pinned view model as a project with sprints off gets it: its four periods are weeks, the last one still running. */
export function stubWeeks(patch: Partial<InspectionMetricsViewDto> = {}): InspectionMetricsViewDto {
  let json = JSON.stringify(stubView());
  const weeks = [
    ['Sprint 21', 'S21', '14 Sep'],
    ['Sprint 22', 'S22', '28 Sep'],
    ['Sprint 23', 'S23', '5 Oct'],
    ['Sprint 24', 'S24', '12 Oct'],
  ] as const;
  // The fixture's one task and bug title that speak of sprints are a team's own words; a weeks project has its own.
  json = json.replaceAll('Sprint name cut off', 'Page name cut off');
  for (const [name, short, day] of weeks) {
    json = json.replaceAll(`"${name}"`, `"Week of ${day}"`).replaceAll(`"${short}"`, `"${day}"`);
  }
  const view = JSON.parse(json) as InspectionMetricsViewDto;
  const dates = ['14 Sep – 20 Sep', '28 Sep – 4 Oct', '5 Oct – 11 Oct', '12 Oct – 18 Oct'];
  return {
    ...view,
    cadence: 'weeks',
    periods: view.periods.map((period, i) => ({ ...period, datesLabel: dates[i] })),
    ...patch,
  };
}

/** A project of weeks with no work ended yet: no week at all, while its bugs read 0. */
export function stubNoWeeks(): InspectionMetricsViewDto {
  const view = stubWeeks();
  return {
    ...view,
    coverage: { tasks: 0, withCommitTime: 0, percent: null },
    headline: { finished: null, soFar: null, quarterToDate: null, lastQuarter: null },
    periods: [],
    quarters: [],
    longest: [],
    leftOut: [],
    bugs: [],
    periodDetail: null,
    cost:
      view.cost === null
        ? null
        : {
            ...view.cost,
            periods: [],
            quarters: [],
            headline: { finished: null, soFar: null, quarterToDate: null, lastQuarter: null },
            mostTokens: [],
            byFeature: [],
          },
  };
}

/**
 * `count` weeks, oldest first, as range=all sends them: each repeats one of the pinned weeks' numbers under its own id,
 * name and quarter. The labels are made up here; the page never works out a date.
 */
export function stubManyWeeks(count: number): InspectionMetricsViewDto {
  const view = stubWeeks();
  const costs = view.cost?.periods ?? [];
  const periods = Array.from({ length: count }, (_, i) => {
    const day = `${(i % 28) + 1} Sep`;
    const fromNow = count - 1 - i;
    return {
      ...view.periods[i % 3],
      id: weekId(730000 + i * 7),
      name: `Week of ${day} ${2016 + Math.floor(i / 52)}`,
      shortName: day,
      quarter: `Q${(Math.floor((i % 52) / 13) % 4) + 1} ${2016 + Math.floor(i / 52)}`,
      inProgress: fromNow === 0,
      dots: view.periods[i % 3].dots.map((dot) => ({ ...dot, taskKey: `${dot.taskKey}-${i}` })),
    };
  });
  const quarters = [...new Set(periods.map((p) => p.quarter))].map((quarter) => ({
    ...view.quarters[0],
    quarter,
    toDate: quarter === periods[count - 1].quarter,
    periodIds: periods.filter((p) => p.quarter === quarter).map((p) => p.id),
  }));
  const rows = (view.cuts ?? fixture.cuts ?? []).map((row) => ({
    ...row,
    cells: periods.map((_, i) => row.cells[i % row.cells.length]),
  }));
  return {
    ...view,
    range: 'all',
    cut: 'feature',
    cuts: rows,
    periods,
    quarters,
    cost:
      view.cost === null
        ? null
        : {
            ...view.cost,
            periods: periods.map((p, i) => ({ ...costs[i % costs.length], periodId: p.id })),
          },
  };
}
