import { expect, test } from '@playwright/experimental-ct-react';
import { boardTestIds } from '../board/testIds';
import { componentTestIds } from '../../components/testIds';
import { boards, featureRow, stubTaskBoards } from './ct/fixtures';
import { TaskBoardsHarness } from './ct/TaskBoardsHarness';
import { taskBoardsTestIds as ids } from './testIds';

const at = { hooksConfig: { route: '/p/SHIP/task-boards' } };

test('TaskBoardsPage_ShouldShowEachFeatureThenNoFeature', async ({ mount, page }) => {
  await stubTaskBoards(page, boards);
  const screen = await mount(<TaskBoardsHarness />, at);

  const rows = screen.getByTestId(ids.row);
  await expect(rows).toHaveCount(2);
  await expect(rows.nth(0)).toContainText('Checkout v2');
  await expect(rows.nth(0)).toContainText('SHIP-101');
  await expect(rows.nth(0).getByTestId(ids.stories)).toHaveText('4 of 8 closed');
  await expect(rows.nth(0).getByTestId(ids.estimate)).toHaveText('13 of 26');
  const points = rows.nth(0).getByTestId(componentTestIds.splitBar);
  await expect(points).toHaveAttribute('data-done', '50');
  await expect(points).toHaveAttribute('data-in-progress', '19');
  // A Feature with no points counts its stories and bugs instead.
  await expect(rows.nth(1)).toContainText('SHIP-103 · 1 Feature under it');
  const stories = rows.nth(1).getByTestId(componentTestIds.splitBar);
  await expect(stories).toHaveAttribute('data-done', '25');
  await expect(stories).toHaveAttribute('data-in-progress', '25');
  await expect(rows.nth(1).getByTestId(ids.estimate)).toHaveText('');

  const noFeature = screen.getByTestId(ids.noFeature);
  await expect(noFeature.getByTestId(ids.stories)).toHaveText('0 of 1 closed · 2 loose tasks');
  await expect(noFeature.getByTestId(ids.estimate)).toHaveText('0 of 2');
  await expect(screen.getByTestId(ids.empty)).toHaveCount(0);
});

test('TaskBoardsPage_WhenEveryEstimateIsZero_ShouldBarTheStories', async ({ mount, page }) => {
  const zero = { pointsDone: 0, pointsInProgress: 0, pointsTotal: 0 };
  await stubTaskBoards(page, { ...boards, features: [featureRow(zero)] });
  const screen = await mount(<TaskBoardsHarness />, at);

  const bar = screen.getByTestId(ids.row).getByTestId(componentTestIds.splitBar);
  await expect(bar).toHaveAttribute('data-done', '50');
  await expect(bar).toHaveAttribute('data-in-progress', '25');
});

test('TaskBoardsPage_ShouldNameWhatTheNoFeatureLinkOpens', async ({ mount, page }) => {
  await stubTaskBoards(page, boards);
  const screen = await mount(<TaskBoardsHarness />, at);

  await expect(screen.getByTestId(ids.noFeatureOpen)).toHaveAccessibleName(
    'Open the No Feature board',
  );
});

test('TaskBoardsPage_WhenATitleIsLong_ShouldWrapBesideItsTypeIcon', async ({ mount, page }) => {
  const title = 'A long Feature title that has to wrap '.repeat(5).trim();
  await stubTaskBoards(page, { ...boards, features: [featureRow({ title })] });
  const screen = await mount(<TaskBoardsHarness />, at);

  const row = screen.getByTestId(ids.row);
  const icon = (await row.getByTestId(componentTestIds.typeIcon).boundingBox())!;
  const text = (await row.getByTestId(ids.rowTitle).boundingBox())!;
  // More than one line, the first of them level with the icon and to its right.
  expect(text.height).toBeGreaterThan(icon.height * 2);
  expect(text.x).toBeGreaterThanOrEqual(icon.x + icon.width);
  expect(Math.abs(text.y - icon.y)).toBeLessThan(icon.height / 2);
});

test('TaskBoardsPage_WhenInTokens_ShouldShowTheTotalAndWhatIsLeft', async ({ mount, page }) => {
  const tokens = { total: 1240000, left: 610000, unestimated: 0 };
  const noPoints = { pointsDone: null, pointsInProgress: null, pointsTotal: null };
  await stubTaskBoards(page, {
    features: [featureRow({ ...noPoints, tokens })],
    noFeature: { ...boards.noFeature, ...noPoints, tokens },
  });
  const screen = await mount(<TaskBoardsHarness />, at);

  const estimate = screen.getByTestId(ids.row).getByTestId(ids.estimate);
  await expect(estimate).toHaveText('1.24m tokens, 610k left');
  await expect(screen.getByTestId(ids.table).locator('th').nth(3)).toHaveText('Tokens');
  await expect(screen.getByTestId(ids.row).getByTestId(componentTestIds.splitBar)).toHaveAttribute(
    'data-done',
    '50',
  );
});

test('TaskBoardsPage_WhenARowIsClicked_ShouldOpenItsBoardAndReportIt', async ({ mount, page }) => {
  const opened = await stubTaskBoards(page, boards);
  const screen = await mount(<TaskBoardsHarness />, at);

  await screen.getByTestId(ids.row).nth(0).getByTestId(ids.stories).click();

  await expect(screen.getByTestId(boardTestIds.locationProbe)).toHaveText(
    '/p/SHIP/items/SHIP-101/board',
  );
  await expect.poll(() => opened).toEqual([{ from: 'taskBoards' }]);
});

test('TaskBoardsPage_WhenARowsTitleIsClicked_ShouldReportItOnce', async ({ mount, page }) => {
  const opened = await stubTaskBoards(page, boards);
  const screen = await mount(<TaskBoardsHarness />, at);

  await screen.getByTestId(ids.rowTitle).nth(0).click();

  await expect(screen.getByTestId(boardTestIds.locationProbe)).toHaveText(
    '/p/SHIP/items/SHIP-101/board',
  );
  await expect.poll(() => opened).toEqual([{ from: 'taskBoards' }]);
});

test('TaskBoardsPage_WhenNoFeatureIsOpened_ShouldShowItsBoard', async ({ mount, page }) => {
  await stubTaskBoards(page, boards);
  const screen = await mount(<TaskBoardsHarness />, at);

  await screen.getByTestId(ids.noFeature).getByTestId(ids.stories).click();

  await expect(screen.getByTestId(boardTestIds.locationProbe)).toHaveText(
    '/p/SHIP/task-boards/none',
  );
});

test('TaskBoardsPage_WhenThereAreNoFeatures_ShouldOfferNewFeature', async ({ mount, page }) => {
  await stubTaskBoards(page, { ...boards, features: [] });
  const screen = await mount(<TaskBoardsHarness />, at);

  await expect(screen.getByTestId(ids.empty)).toContainText(
    'No Features to work on. Create a Feature and add stories to it.',
  );
  await expect(screen.getByTestId(ids.noFeature)).toBeVisible();
  await screen.getByTestId(ids.newFeature).click();

  await expect(screen.getByTestId(boardTestIds.locationProbe)).toHaveText(
    '/p/SHIP/backlogs/features?new=feature',
  );
});

test('TaskBoardsPage_WhenTheReadFails_ShouldOfferRetry', async ({ mount, page }) => {
  let failing = true;
  await page.route('**/api/projects/p1/task-boards', (r) =>
    failing
      ? r.fulfill({ status: 500, json: { error: 'Broken', code: 'error' } })
      : r.fulfill({ json: boards }),
  );
  const screen = await mount(<TaskBoardsHarness />, at);
  await expect(screen.getByTestId(ids.failed)).toContainText('Could not load the task boards.');

  failing = false;
  await screen.getByTestId(ids.retry).click();

  await expect(screen.getByTestId(ids.row)).toHaveCount(2);
  await expect(screen.getByTestId(ids.failed)).toHaveCount(0);
});
