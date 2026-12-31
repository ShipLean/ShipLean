// Mounting helpers for the specs that drive the whole Inspection page: the project list beside the pinned stubs, and
// what the page says.
import type { Page } from 'playwright';
import type { ProjectSummaryDto } from '@shiplean/core/api/projects';
import { projectDto, stubProjectApi } from '../../../pages/pagesFixtures';
import { inspectionMetricsTestIds as ids } from '../testIds';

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
