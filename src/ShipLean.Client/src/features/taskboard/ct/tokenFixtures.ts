import type { TokenEstimateDto, TokenTotalDto } from '@shiplean/core/api/estimates';
import type { CardDto, TaskboardRowDto, TaskboardViewDto } from '@shiplean/core/api/views';
import { TOKEN_SAMPLES, withTokens } from '../../../components/estimate/ct/tokenSamples';
import { PROJECT, VIEW } from './fixtures';

// The Taskboard of a token project: no points anywhere, and every card carries its estimate.
export const TOKEN_ESTIMATES: Record<string, TokenEstimateDto> = {
  // Its tasks: 120k, none and 60k. The sum is the server's, never worked out here.
  'SHIP-141': { own: null, childSum: 180_000, left: 120_000, unestimated: 1, sumOver: false },
  'SHIP-173': TOKEN_SAMPLES.largeTask,
  'SHIP-172': TOKEN_SAMPLES.none,
  'SHIP-171': { own: 60_000, childSum: null, left: 0, unestimated: 0, sumOver: false },
};

export const tokenCard = (card: CardDto): CardDto =>
  withTokens(card, TOKEN_ESTIMATES[card.key] ?? TOKEN_SAMPLES.own);

// 75 characters: longer than a phone's lane, so it must be cut short and leave the estimate room.
const LONG_TITLE = 'Let a planner move every unfinished story to the next sprint in a single go';

export const withLongTitles = <T extends { rows: TaskboardRowDto[] }>(view: T): T => ({
  ...view,
  rows: view.rows.map((row) => ({
    ...row,
    parent: row.parent && { ...row.parent, title: LONG_TITLE },
  })),
});

const tokenCells = (cells: TaskboardRowDto['cells']) =>
  cells.map((cell) => ({ ...cell, tasks: cell.tasks.map(tokenCard) }));

export const tokenRow = <T extends TaskboardRowDto>(row: T): T => ({
  ...row,
  parent: row.parent && tokenCard(row.parent),
  cells: tokenCells(row.cells),
});

export const tokenPeople = (rows: TaskboardViewDto['peopleRows']) =>
  rows.map((row) => ({ ...row, cells: tokenCells(row.cells) }));

export const TOKEN_VIEW: TaskboardViewDto = {
  ...VIEW,
  rows: VIEW.rows.map(tokenRow),
  peopleRows: tokenPeople(VIEW.peopleRows),
};

export const tokenTotal = (total: number, left: number, unestimated = 0): TokenTotalDto => ({
  total,
  left,
  unestimated,
});

// The part of Playwright's Page these stubs use (the CT package does not re-export the types).
interface Page {
  route(
    url: string,
    handler: (route: {
      fulfill(response: { contentType: string; body: string }): Promise<void>;
    }) => Promise<void>,
  ): Promise<unknown>;
}

/** The projects list, where a header with no row at hand reads the unit. */
export async function stubTokenProject(page: Page) {
  await page.route('**/api/projects', (route) =>
    route.fulfill({
      contentType: 'application/json',
      body: JSON.stringify([{ ...PROJECT, estimateUnit: 'tokens' }]),
    }),
  );
}
