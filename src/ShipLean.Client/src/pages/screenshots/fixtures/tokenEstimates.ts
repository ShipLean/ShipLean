import { expect } from '@playwright/experimental-ct-react';
import type { TokenEstimateDto } from '@shiplean/core/api/estimates';
import type {
  BacklogRowDto,
  BoardViewDto,
  CardDto,
  FeatureBoardViewDto,
  TaskboardRowDto,
} from '@shiplean/core/api/views';
import type { SprintMetricsDto } from '@shiplean/core/api/sprints';
import type { WorkItemDto } from '@shiplean/core/api/workItems';
import { TOKEN_SAMPLES, withTokens } from '../../../components/estimate/ct/tokenSamples';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { tokenTotal } from '../../../features/taskboard/ct/tokenFixtures';
import { treeRows, treeView } from '../../../features/backlog/ct/fixtures';
import { stubBacklog } from '../../../features/backlog/ct/stubApi';
import { PROJECT_ID } from '../../../features/settings/draft/ct/projectDto';
import { stubEstimates } from '../../../features/settings/draft/ct/estimateStubs';
import { PEOPLE, SHELL_MEMBERS, SHELL_PROJECT, SHELL_SPRINTS, stubShell } from '../shellStub';
import type { Page } from '../shoot';
import { featuresBoardSwimlanes } from './boards';
import { FEATURE_BOARD_PARENT_VIEW } from './featureBoardView';
import { checkoutV2 } from './feature';
import { SPRINT_24, sprintItems, sprintsWithGoals, stubSprintBacklog } from './sprints';
import { attachments, comments, revisions, savedCardStory, workItemStates } from './workItem';
import { stubApi } from '../../../features/workItem/ct/stubApi';
import { stubSide } from '../../../features/workItem/ct/stubSide';
import { SECTION } from '../../../features/taskChanges/ct/fixtures';
import { featureTestIds } from '../../../features/feature/testIds';
import { workItemTestIds } from '../../../features/workItem/testIds';

// The sample data of the token-mode page shots (desktop and phone): the pages' own sample items with the estimates a
// token project sends. Sums are written here as the server's, so each must agree with what its picture draws under it:
// an own number wins, a closed item has nothing left, and a sum is over only when more than 25% above the own number.

const own = (value: number, left = value): TokenEstimateDto => ({
  ...TOKEN_SAMPLES.own,
  own: value,
  left,
});
const sum = (childSum: number, left: number, unestimated = 0): TokenEstimateDto => ({
  ...TOKEN_SAMPLES.sumOnly,
  childSum,
  left,
  unestimated,
});
const over = (value: number, childSum: number, left = value): TokenEstimateDto => ({
  ...own(value, left),
  childSum,
  sumOver: true,
});
// 750_400 still reads 750k, and is over 600k by more than the quarter the server allows.
const overSum = over(600_000, 750_400);
const short = own(850);
const none = TOKEN_SAMPLES.none;

/** Makes the shell's project and project list say tokens. Call after the other stubs: the last route wins. */
export async function inTokens(page: Page) {
  const project = { ...SHELL_PROJECT, estimateUnit: 'tokens' };
  await page.route('**/api/projects', (route) => route.fulfill({ json: [project] }));
  await page.route('**/api/projects/by-key/SHIP', (route) => route.fulfill({ json: project }));
}

// ---- Stories tree and Stories list ----

const TREE_TOKENS: Record<string, TokenEstimateDto> = {
  // SHIP-160 (its own Feature is removed), SHIP-101 and SHIP-102. SHIP-101's own estimate stops the count there.
  'SHIP-90': sum(1_030_000, 1_030_000),
  // SHIP-141 and SHIP-144; SHIP-110 has nothing under it that is estimated.
  'SHIP-101': { ...overSum, unestimated: 1 },
  'SHIP-102': sum(120_000, 120_000),
  'SHIP-110': { ...none, unestimated: 1 },
  'SHIP-141': short,
  'SHIP-144': own(749_550),
  'SHIP-150': none,
  'SHIP-129': own(120_000),
  'SHIP-160': own(310_000),
  'SHIP-170': TOKEN_SAMPLES.sumOnly,
  // The No parent group, which has no key: SHIP-170 alone.
  '': sum(590_000, 310_000, 1),
};

export const tokenTreeRows: BacklogRowDto[] = treeRows().rows.map((row) =>
  withTokens(row, TREE_TOKENS[row.key]!),
);

export async function stubTokenTree(page: Page) {
  await stubShell(page);
  await stubBacklog(page, treeView(tokenTreeRows));
  await inTokens(page);
}

// ---- Features board ----

// A card in Done is closed, so has nothing left. SHIP-106 has no stories, so no sum.
const FEATURE_TOKENS: Record<string, TokenEstimateDto> = {
  'SHIP-106': own(600_000),
  'SHIP-109': TOKEN_SAMPLES.sumOnly,
  'SHIP-107': short,
  'SHIP-108': { ...none, unestimated: 2 },
  'SHIP-104': own(600_000),
  'SHIP-101': overSum,
  'SHIP-102': TOKEN_SAMPLES.sumOnly,
  'SHIP-103': short,
  'SHIP-111': sum(590_000, 0),
  'SHIP-112': own(600_000, 0),
  'SHIP-105': over(600_000, 750_400, 0),
  'SHIP-110': sum(590_000, 0, 1),
  'SHIP-113': own(850, 0),
};

export function tokenFeaturesBoard(): BoardViewDto {
  const view = featuresBoardSwimlanes();
  // The totals are of the open cards: SHIP-106 in Expedite, eight in the default lane.
  return {
    ...view,
    openPoints: 0,
    tokens: tokenTotal(3_571_700, 2_421_700, 4),
    lanes: view.lanes.map((lane, index) => ({
      ...lane,
      openPoints: 0,
      tokens: index === 0 ? tokenTotal(600_000, 600_000) : tokenTotal(2_971_700, 1_821_700, 4),
      cells: lane.cells.map((cell) => ({
        ...cell,
        cards: cell.cards.map((card) => withTokens(card, FEATURE_TOKENS[card.key]!)),
      })),
    })),
  };
}

// ---- A Feature's page ----

// Four stories that add up to the Feature's 750_400.
const FEATURE_STORIES = [
  { key: 'SHIP-141', title: 'Pay with saved card', tokens: TOKEN_SAMPLES.sumOnly },
  { key: 'SHIP-144', title: 'Review step before paying', tokens: short },
  { key: 'SHIP-129', title: 'Save a card at checkout', tokens: own(159_550) },
  { key: 'SHIP-153', title: 'Email receipts', tokens: none },
];

export const tokenFeature: WorkItemDto = {
  ...checkoutV2,
  points: null,
  tokens: { ...overSum, unestimated: 2 },
  children: FEATURE_STORIES.map((story) => ({
    ...checkoutV2.children[0]!,
    ...story,
    id: story.key,
    points: null,
  })),
};

// ---- A Story's page ----

const TASK_TOKENS = [TOKEN_SAMPLES.largeTask, short, none];

export const tokenStory: WorkItemDto = {
  ...savedCardStory,
  points: null,
  tokens: sum(120_850, 120_850, 1),
  children: savedCardStory.children.map((child, i) => ({
    ...child,
    points: null,
    tokens: TASK_TOKENS[i % TASK_TOKENS.length],
  })),
};

// The stubs of the work item page's shots (workItem.spec.tsx keeps its own to itself).
export async function stubTokenStory(page: Page) {
  await stubShell(page);
  await stubApi(page, tokenStory);
  // The form fixture's states, members and sprints are registered last and win; put the shell's back.
  await page.route('**/api/projects/p1/states', (route) => route.fulfill({ json: workItemStates }));
  await page.route('**/api/projects/p1/members', (route) => route.fulfill({ json: SHELL_MEMBERS }));
  await page.route('**/api/projects/p1/sprints', (route) => route.fulfill({ json: SHELL_SPRINTS }));
  await page.route('**/api/work-items/*/comments', (route) => route.fulfill({ json: comments }));
  await page.route('**/api/work-items/*/commits', (route) => route.fulfill({ json: SECTION }));
  await page.route('**/api/work-items/*/retros', (route) =>
    route.fulfill({ json: { cards: [], rows: [] } }),
  );
  // A project in tokens shows no story point changes in its history.
  const history = revisions.map((revision) => ({
    ...revision,
    changes: revision.changes.filter((change) => change.field !== 'points'),
  }));
  await stubSide(page, PEOPLE.priya, attachments, history);
  await inTokens(page);
}

export async function storyReady(page: Page) {
  await expect(page.getByTestId(workItemTestIds.title)).toBeVisible();
  await expect(page.getByTestId(workItemTestIds.links)).toBeVisible();
  await expect(page.getByTestId(workItemTestIds.tasks)).toBeVisible();
  await expect(page.getByTestId(workItemTestIds.commentsCount)).toHaveText('3');
  await expect(page.getByTestId(featureTestIds.railItem)).toHaveCount(2);
  await expect(page.getByTestId(workItemTestIds.history)).toBeVisible();
  await expectMarks(page, ['120k', '850', '?']);
}

// ---- The board of one Feature ----

const parent = FEATURE_BOARD_PARENT_VIEW;

// Each story's sum is its tasks' below; a resolved task is still open, a completed one has nothing left.
const BOARD_TOKENS: Record<string, TokenEstimateDto> = {
  'SHIP-141': sum(180_000, 180_000, 1),
  'SHIP-171': own(60_000),
  'SHIP-172': none,
  'SHIP-173': TOKEN_SAMPLES.largeTask,
  'SHIP-138': sum(850, 0),
  'SHIP-174': short,
  'SHIP-144': sum(100_000, 40_000),
  'SHIP-175': own(60_000),
  'SHIP-176': own(40_000),
  // Its own 80k, under tasks of 101_700.
  'SHIP-129': over(80_000, 101_700),
  'SHIP-177': short,
  'SHIP-178': own(60_000),
  'SHIP-179': own(40_000),
  'SHIP-180': short,
  'SHIP-133': sum(60_000, 0),
  'SHIP-181': own(60_000),
  // No story's: only the people rows, which this view doesn't draw, hold them.
  'SHIP-182': own(40_000),
  'SHIP-183': short,
};

const boardCard = (card: CardDto): CardDto => {
  const tokens = BOARD_TOKENS[card.key]!;
  return withTokens(card, card.state.category === 'completed' ? { ...tokens, left: 0 } : tokens);
};

const boardCells = (cells: TaskboardRowDto['cells']) =>
  cells.map((cell) => ({ ...cell, tasks: cell.tasks.map(boardCard) }));

const boardRow = <T extends TaskboardRowDto>(row: T): T => ({
  ...row,
  parent: row.parent && boardCard(row.parent),
  cells: boardCells(row.cells),
});

// The stories of each section added up: SHIP-141 and SHIP-138, then SHIP-144, SHIP-129 and SHIP-133.
const SECTION_TOTALS = [
  tokenTotal(180_850, 180_000, 1),
  tokenTotal(240_000, 120_000),
  tokenTotal(0, 0),
];

export const tokenFeatureBoard: FeatureBoardViewDto = {
  ...parent,
  header: {
    ...parent.header,
    pointsClosed: null,
    pointsTotal: null,
    tokens: tokenTotal(420_850, 300_000, 1),
  },
  sections: parent.sections.map((section, i) => ({
    ...section,
    pointsClosed: null,
    pointsTotal: null,
    tokens: SECTION_TOTALS[i],
  })),
  rows: parent.rows.map(boardRow),
  peopleRows: parent.peopleRows.map((row) => ({ ...row, cells: boardCells(row.cells) })),
};

// ---- The sprint's Backlog ----

// Each story's sum is its tasks' below. A completed item has nothing left.
const SPRINT_TOKENS: Record<string, TokenEstimateDto> = {
  'SHIP-141': sum(590_000, 590_000, 1),
  'SHIP-302': own(470_000),
  'SHIP-303': own(120_000),
  'SHIP-304': none,
  'SHIP-138': sum(60_000, 0),
  'SHIP-307': own(60_000),
  'SHIP-144': sum(120_850, 850),
  'SHIP-310': own(120_000),
  'SHIP-311': short,
  'SHIP-129': overSum,
  'SHIP-314': none,
  'SHIP-315': own(629_550),
  'SHIP-316': own(120_000),
  'SHIP-317': short,
  'SHIP-150': own(60_000),
  'SHIP-320': none,
};

const tokenSprintItems: WorkItemDto[] = sprintItems.map((item) => {
  const tokens = SPRINT_TOKENS[item.key] ?? none;
  return {
    ...item,
    points: null,
    tokens: item.state.category === 'completed' ? { ...tokens, left: 0 } : tokens,
  };
});

const sprintMetrics: SprintMetricsDto = {
  sprintId: SPRINT_24,
  committed: 0,
  completed: 0,
  remaining: 0,
  burndown: [],
  workingDays: [],
  tokens: tokenTotal(1_430_850, 1_190_850, 1),
};

export const SPRINT_BACKLOG_ROUTE = `/p/SHIP/sprints/${SPRINT_24}/backlog`;

export async function stubTokenSprintBacklog(page: Page) {
  await stubShell(page, { sprints: sprintsWithGoals });
  await stubSprintBacklog(page, tokenSprintItems);
  await page.route(`**/api/sprints/${SPRINT_24}/metrics`, (route) =>
    route.fulfill({ json: sprintMetrics }),
  );
  await inTokens(page);
}

// ---- The Estimates panel ----

export async function stubTokenEstimatesPanel(page: Page) {
  const project = { ...SHELL_PROJECT, id: PROJECT_ID };
  await stubShell(page, { project });
  await stubEstimates(page);
  // The settings stub's own list has no name or role, which the shell's project picker draws.
  await page.route('**/api/projects', (route) =>
    route.fulfill({ json: [{ ...project, estimateUnit: 'points' }] }),
  );
}

/** Waits until each of these estimates is drawn, so a shot never catches a page before its numbers. */
export const expectMarks = (page: Page, texts: string[]) =>
  Promise.all(
    texts.map((text) =>
      expect(
        page
          .getByTestId(estimateTestIds.mark)
          // "?" alone is an item with no estimate, not the "+1?" of a sum with a part missing.
          .filter({ hasText: text === '?' ? /^\?$/ : text })
          .first(),
      ).toBeVisible(),
    ),
  );
