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
// token project sends. Sums are written here as the server's, never added up from the rows.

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
const overSum: TokenEstimateDto = { ...TOKEN_SAMPLES.ownAndSum, sumOver: true };
const short = own(850);
const none = TOKEN_SAMPLES.none;

/** One of each form, repeated over a list that has no estimates of its own. */
const FORMS = [overSum, TOKEN_SAMPLES.sumOnly, short, none, TOKEN_SAMPLES.own];
const form = (i: number) => FORMS[i % FORMS.length]!;

/** Makes the shell's project and project list say tokens. Call after the other stubs: the last route wins. */
export async function inTokens(page: Page) {
  const project = { ...SHELL_PROJECT, estimateUnit: 'tokens' };
  await page.route('**/api/projects', (route) => route.fulfill({ json: [project] }));
  await page.route('**/api/projects/by-key/SHIP', (route) => route.fulfill({ json: project }));
}

// ---- Stories tree and Stories list ----

const TREE_TOKENS: Record<string, TokenEstimateDto> = {
  'SHIP-90': sum(1_250_000, 640_000, 2),
  'SHIP-101': overSum,
  'SHIP-102': sum(120_000, 120_000),
  'SHIP-110': none,
  'SHIP-141': short,
  'SHIP-144': own(60_000),
  'SHIP-150': none,
  'SHIP-129': own(120_000),
  'SHIP-160': own(310_000),
  'SHIP-170': TOKEN_SAMPLES.sumOnly,
};

export const tokenTreeRows: BacklogRowDto[] = treeRows().rows.map((row) =>
  withTokens(row, TREE_TOKENS[row.key] ?? sum(590_000, 310_000, 1)),
);

export async function stubTokenTree(page: Page) {
  await stubShell(page);
  await stubBacklog(page, treeView(tokenTreeRows));
  await inTokens(page);
}

// ---- Features board ----

export function tokenFeaturesBoard(): BoardViewDto {
  const view = featuresBoardSwimlanes();
  let n = 0;
  return {
    ...view,
    openPoints: 0,
    tokens: tokenTotal(2_450_000, 1_120_000, 3),
    lanes: view.lanes.map((lane, index) => ({
      ...lane,
      openPoints: 0,
      tokens: index === 0 ? tokenTotal(600_000, 600_000) : tokenTotal(1_850_000, 520_000, 3),
      cells: lane.cells.map((cell) => ({
        ...cell,
        cards: cell.cards.map((card) => withTokens(card, form(n++))),
      })),
    })),
  };
}

// ---- A Feature's page ----

export const tokenFeature: WorkItemDto = {
  ...checkoutV2,
  points: null,
  tokens: overSum,
  children: checkoutV2.children.map((child, i) => ({
    ...child,
    points: null,
    tokens: form(i + 1),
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

const BOARD_TOKENS: Record<string, TokenEstimateDto> = {
  'SHIP-141': sum(180_000, 120_000, 1),
  'SHIP-153': own(60_000, 0),
  'SHIP-144': short,
  'SHIP-129': overSum,
  'SHIP-150': own(60_000, 0),
  'SHIP-171': own(60_000, 0),
  'SHIP-172': none,
  'SHIP-173': TOKEN_SAMPLES.largeTask,
};
// The tasks the list above does not name.
const OTHER_TASK_TOKENS = [short, own(60_000), own(40_000)];

const boardCard = (card: CardDto): CardDto =>
  withTokens(
    card,
    BOARD_TOKENS[card.key] ??
      OTHER_TASK_TOKENS[Number(card.key.split('-')[1]) % OTHER_TASK_TOKENS.length]!,
  );

const boardCells = (cells: TaskboardRowDto['cells']) =>
  cells.map((cell) => ({ ...cell, tasks: cell.tasks.map(boardCard) }));

const boardRow = <T extends TaskboardRowDto>(row: T): T => ({
  ...row,
  parent: row.parent && boardCard(row.parent),
  cells: boardCells(row.cells),
});

const SECTION_TOTALS = [
  tokenTotal(240_000, 120_000, 1),
  tokenTotal(660_000, 270_000),
  tokenTotal(0, 0),
];

export const tokenFeatureBoard: FeatureBoardViewDto = {
  ...parent,
  header: {
    ...parent.header,
    pointsClosed: null,
    pointsTotal: null,
    tokens: tokenTotal(900_000, 390_000, 1),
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

const STORY_TOKENS: Record<string, TokenEstimateDto> = {
  'SHIP-141': TOKEN_SAMPLES.sumOnly,
  'SHIP-153': short,
  'SHIP-138': own(40_000, 0),
  'SHIP-144': sum(120_850, 850),
  'SHIP-129': overSum,
  'SHIP-150': own(60_000, 0),
};
const SPRINT_TASK_TOKENS = [TOKEN_SAMPLES.largeTask, short, none, own(60_000)];

const tokenSprintItems: WorkItemDto[] = (() => {
  let tasks = 0;
  return sprintItems.map((item) => ({
    ...item,
    points: null,
    tokens:
      item.type.id === 'task'
        ? SPRINT_TASK_TOKENS[tasks++ % SPRINT_TASK_TOKENS.length]
        : (STORY_TOKENS[item.key] ?? none),
  }));
})();

const sprintMetrics: SprintMetricsDto = {
  sprintId: SPRINT_24,
  committed: 0,
  completed: 0,
  remaining: 0,
  burndown: [],
  workingDays: [],
  tokens: tokenTotal(1_250_000, 590_000, 1),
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
        page.getByTestId(estimateTestIds.mark).filter({ hasText: text }).first(),
      ).toBeVisible(),
    ),
  );
