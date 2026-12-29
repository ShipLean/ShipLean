import { expect, test } from '@playwright/experimental-ct-react';
import type { Locator } from 'playwright';
import { AppRoutes } from '../AppRoutes';
import { card, cell, lane, storiesBoard } from '../features/board/ct/fixtures';
import { stubBoard } from '../features/board/ct/stubApi';
import { boardTestIds } from '../features/board/testIds';
import { featureBoardTestIds } from '../features/featureBoard/testIds';
import { stubTaskboard } from '../features/taskboard/ct/stubApi';
import { taskboardTestIds } from '../features/taskboard/testIds';
import { appTestIds } from '../testIds';
import { FEATURE_BOARD_PARENT_VIEW } from './screenshots/fixtures/featureBoardView';
import {
  FEATURE_BOARD_PARENT_ROUTE,
  arrangeFeatureBoard,
  featureBoardReady,
} from './screenshots/fixtures/featureBoardStubs';
import { TASKBOARD_VIEW } from './screenshots/fixtures/taskboardView';
import { stubShell } from './screenshots/shellStub';

// The boards in the real shell, in a window too short for them: the filters and the column headers stay in view.
test.use({ viewport: { width: 1200, height: 480 } });

type Page = Parameters<Parameters<typeof test>[2]>[0]['page'];

const top = async (locator: Locator) => (await locator.boundingBox())!.y;
const bottom = async (locator: Locator) => {
  const box = (await locator.boundingBox())!;
  return box.y + box.height;
};
const main = (page: Page) => page.getByTestId(appTestIds.shellMain);

// Scrolls with the wheel over the cards, as a person does, so whichever element scrolls is the one that moves.
async function wheelOver(page: Page, over: Locator, by: number) {
  const box = (await over.boundingBox())!;
  await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2);
  await page.mouse.wheel(0, by);
}

const longBoard = () => {
  const base = storiesBoard();
  const keys = Array.from({ length: 12 }, (_, index) => `SHIP-${index + 500}`);
  return {
    ...base,
    lanes: base.lanes.map((candidate) =>
      candidate.id === 'lane-default'
        ? lane({
            ...candidate,
            cells: [
              cell(
                'col-new',
                keys.map((key) => card({ key })),
              ),
              cell('col-ready'),
              cell('col-ready', [], { doneHalf: true }),
              cell('col-prog'),
              cell('col-done'),
            ],
          })
        : candidate,
    ),
  };
};

test('LevelBoard_WhenTheCardsScroll_ShouldKeepTheToolbarFiltersAndColumnHeadersInView', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  await stubBoard(page, longBoard());
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/boards/stories' },
  });
  await page.getByTestId(boardTestIds.filterToggle).click();
  const pinned = [
    page.getByTestId(boardTestIds.toolbar),
    page.getByTestId(boardTestIds.filterBar),
    page.getByTestId(boardTestIds.columnHeader).first(),
  ];
  await expect(pinned[1]!).toBeVisible();
  const before = await Promise.all(pinned.map(top));
  const firstCard = page.getByTestId(boardTestIds.card).first();
  const cardTop = await top(firstCard);

  await wheelOver(page, firstCard, 300);

  await expect.poll(() => top(firstCard)).toBeLessThan(cardTop - 200);
  // The header has 8px of space above it at rest, and keeps it when it sticks.
  expect(await Promise.all(pinned.map(top))).toEqual(before);
  // The cards run to the bottom of the window.
  expect(await bottom(page.getByTestId(boardTestIds.view))).toBeCloseTo(
    await bottom(main(page)),
    0,
  );
  // The page itself does not scroll: the grid does.
  expect(await main(page).evaluate((el) => el.scrollHeight - el.clientHeight)).toBe(0);
});

test('Taskboard_WhenThePageScrolls_ShouldKeepTheToolbarOverTheColumnHeaders', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  await stubTaskboard(page, TASKBOARD_VIEW);
  // The Taskboard stub treats every preference PUT as its own; the shell's recent-projects write must not reach it.
  await page.route('**/api/me/preferences/recentProjects', (r) => r.fulfill({ status: 204 }));
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/sprints/sprint-24/taskboard' },
  });
  await expect(page.getByTestId(taskboardTestIds.card).first()).toBeVisible();
  const bar = page.getByTestId(taskboardTestIds.stickyBar);
  const mainTop = await top(main(page));
  expect(await top(bar)).toBeGreaterThan(mainTop + 20);

  await main(page).evaluate((el) => el.scrollTo({ top: el.scrollHeight }));

  await expect.poll(() => top(bar)).toBeCloseTo(mainTop, 0);
  const header = page.getByTestId(taskboardTestIds.columnHeader).first();
  expect(Math.abs((await top(header)) - (await bottom(bar)))).toBeLessThanOrEqual(1);
});

test('FeatureBoard_WhenThePageScrolls_ShouldKeepTheToolbarOverTheColumnHeaders', async ({
  mount,
  page,
}) => {
  await arrangeFeatureBoard(page, FEATURE_BOARD_PARENT_VIEW);
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: FEATURE_BOARD_PARENT_ROUTE },
  });
  await featureBoardReady(page);
  const bar = page.getByTestId(taskboardTestIds.stickyBar);
  const header = page
    .getByTestId(taskboardTestIds.grid)
    .first()
    .getByTestId(taskboardTestIds.columnHeader)
    .first();
  const mainTop = await top(main(page));

  // Scroll the first section's headers 40px past where they stick.
  const past = (await top(header)) - (await bottom(bar)) + (await top(bar)) - mainTop + 40;
  await main(page).evaluate((el, by) => el.scrollTo({ top: by }), past);

  await expect.poll(() => top(bar)).toBeCloseTo(mainTop, 0);
  expect(Math.abs((await top(header)) - (await bottom(bar)))).toBeLessThanOrEqual(1);

  // The add box opens in the bar, so it is in view however far down the page is, and the headers move down for it.
  await page.getByTestId(taskboardTestIds.addStory).click();
  await expect(page.getByTestId(taskboardTestIds.addStoryBox)).toBeInViewport({ ratio: 1 });
  await expect
    .poll(async () => Math.abs((await top(header)) - (await bottom(bar))))
    .toBeLessThanOrEqual(1);
});

test('FeatureBoard_WhenAJumpChipIsClicked_ShouldBringTheSectionInUnderTheToolbar', async ({
  mount,
  page,
}) => {
  await arrangeFeatureBoard(page, FEATURE_BOARD_PARENT_VIEW);
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: FEATURE_BOARD_PARENT_ROUTE },
  });
  await featureBoardReady(page);
  const chip = page.getByTestId(featureBoardTestIds.jumpChip).first();
  const key = (await chip.getAttribute('data-section'))!;

  await chip.click();

  const section = page
    .getByTestId(featureBoardTestIds.section)
    .and(page.locator(`[data-section="${key}"]`))
    .first();
  const bar = page.getByTestId(taskboardTestIds.stickyBar);
  await expect
    .poll(async () => Math.abs((await top(section)) - (await bottom(bar))))
    .toBeLessThanOrEqual(1);
});

test('FeatureBoard_WhenItIsWiderThanThePage_ShouldNotScrollFurtherSidewaysForTheToolbar', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 920, height: 480 });
  await arrangeFeatureBoard(page, FEATURE_BOARD_PARENT_VIEW);
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: FEATURE_BOARD_PARENT_ROUTE },
  });
  await featureBoardReady(page);

  const grid = (await page.getByTestId(taskboardTestIds.grid).first().boundingBox())!;
  const box = (await main(page).boundingBox())!;
  const scrollWidth = await main(page).evaluate((el) => el.scrollWidth);
  expect(scrollWidth).toBeGreaterThan(box.width);
  expect(scrollWidth).toBeLessThanOrEqual(Math.ceil(grid.x - box.x + grid.width) + 16);
});
