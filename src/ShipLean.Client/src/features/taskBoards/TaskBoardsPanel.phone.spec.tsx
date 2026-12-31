import { expect, test } from '@playwright/experimental-ct-react';
import { boardTestIds } from '../board/testIds';
import { boards, stubTaskBoards } from './ct/fixtures';
import { TaskBoardsHarness } from './ct/TaskBoardsHarness';
import { taskBoardsTestIds as ids } from './testIds';

const at = { hooksConfig: { route: '/p/SHIP/task-boards', fullWindow: true } };

test('TaskBoardsPage_WhenOnAPhone_ShouldBeAListThatFits', async ({ mount, page }) => {
  const opened = await stubTaskBoards(page, boards);
  const screen = await mount(<TaskBoardsHarness />, at);

  const rows = screen.getByTestId(ids.row);
  await expect(rows).toHaveCount(2);
  await expect(rows.nth(0).getByTestId(ids.estimate)).toHaveText('13/26 pts');
  await expect(rows.nth(1).getByTestId(ids.estimate)).toHaveText('1/4 closed');
  await expect(screen.getByTestId(ids.noFeature)).toContainText('0/2 pts · 2 loose tasks');
  await expect(screen.getByTestId(ids.table)).toHaveCount(0);
  // The whole panel is the link, so its name says which board it opens.
  await expect(screen.getByTestId(ids.noFeature)).toHaveRole('link');
  await expect(screen.getByTestId(ids.noFeature)).toHaveAccessibleName(/^No Feature /);
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(390);
  await rows.nth(0).click();

  await expect(screen.getByTestId(boardTestIds.locationProbe)).toHaveText(
    '/p/SHIP/items/SHIP-101/board',
  );
  await expect.poll(() => opened).toEqual([{ from: 'taskBoards' }]);
});
