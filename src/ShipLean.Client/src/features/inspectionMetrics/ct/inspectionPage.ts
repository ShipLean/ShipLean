// Mounting helpers for the specs that drive the whole Inspection page: the project list beside the pinned stubs, and
// what the page says.
import type { Page } from 'playwright';
import type { ProjectSummaryDto } from '@shiplean/core/api/projects';
import type { InspectionMetricsViewDto } from '@shiplean/core/api/views';
import { projectDto, stubProjectApi } from '../../../pages/pagesFixtures';
import { inspectionMetricsTestIds as ids } from '../testIds';
import { stubCut } from './stubInspectionMetrics';

export const PERIOD = '00000004-0000-4000-8001-000000000023';

/** Every address of the section, and the root each draws. */
export const SCREENS = [
  ['view=overview', ids.overview],
  ['view=leadtime', ids.leadTime],
  ['view=leadtime&cut=feature', ids.cutTable],
  [`view=period&p=${PERIOD}`, ids.periodHeader],
  [`view=period&p=${PERIOD}&tab=features`, ids.featureRows],
  ['view=quality', ids.qualityPeriodRows],
  ['view=cost', ids.costPeriodRows],
  ['view=json', ids.jsonBody],
] as const;

/** The reply one of those addresses needs, made from a reply for the whole section. */
export function answerFor(query: string, view: InspectionMetricsViewDto): InspectionMetricsViewDto {
  if (query.includes('cut=feature'))
    return { ...view, cut: 'feature', cuts: stubCut('feature').cuts };
  if (query.includes('tab=features'))
    return { ...view, periodDetail: { ...view.periodDetail!, selected: null } };
  return view;
}

export const speaksOfSprints = (lines: readonly string[]) =>
  lines.filter((line) => /sprint/i.test(line));

/** The project list, saying whether SHIP plans in sprints. `held` keeps it unanswered until `release`. */
export async function stubProjects(page: Page, sprintsEnabled: boolean, held = false) {
  let release = () => undefined as void;
  const gate = held ? new Promise<void>((resolve) => (release = resolve)) : Promise.resolve();
  await stubProjectApi(page);
  await page.route('**/api/projects', async (route) => {
    await gate;
    const summary: Partial<ProjectSummaryDto> = { ...projectDto('SHIP'), sprintsEnabled };
    await route.fulfill({ json: [summary] });
  });
  return { release: () => release() };
}

/**
 * Everything the Inspection page says: its text (hidden options and SVG titles included) and every label and tooltip,
 * one string each.
 */
export function saidBy(page: Page): Promise<string[]> {
  return page.getByTestId(ids.page).evaluate((root) => {
    const said: string[] = [];
    const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
    for (let node = walker.nextNode(); node !== null; node = walker.nextNode()) {
      const text = (node.textContent ?? '').trim();
      if (text !== '') said.push(text);
    }
    for (const element of [root, ...root.querySelectorAll('*')]) {
      for (const name of ['aria-label', 'title']) {
        const value = element.getAttribute(name);
        if (value !== null) said.push(value);
      }
    }
    // A sentence split over several text nodes reads whole here.
    said.push(root.textContent ?? '');
    return said;
  });
}
