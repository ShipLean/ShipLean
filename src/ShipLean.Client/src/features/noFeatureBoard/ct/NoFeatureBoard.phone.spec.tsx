import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { touchTestIds } from '../../../touch/testIds';
import { NoFeatureBoardSlot } from '../../../slots/NoFeatureBoardSlot';
import { FeatureBoardSlot } from '../../../slots/FeatureBoardSlot';
import { FEATURE_KEY, FEATURE_VIEW } from '../../featureBoard/ct/fixtures';
import { stubFeatureBoard } from '../../featureBoard/ct/stubFeatureBoard';
import { stubSprintsOff } from '../../shell/shellFixtures';
import { PROJECT } from '../../taskboard/ct/fixtures';
import { taskboardTestIds as ids } from '../../taskboard/testIds';
import { noFeatureBoardTestIds as boardIds } from '../testIds';
import { BOARD, longBoard } from './fixtures';
import { stubNoFeatureBoard } from './stubNoFeatureBoard';

// The No Feature board at 390 px. Runs in the CT phone project.

const route = { hooksConfig: { route: '/p/SHIP/task-boards/none' } };

const card = (page: Page, key: string) =>
  page
    .getByTestId(ids.card)
    .and(page.locator(`[data-key="${key}"]`))
    .first();
const overflow = (page: Page) =>
  page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);

test('NoFeatureBoardPhone_WhenOpened_ShouldFitAndNameTheLooseTasks', async ({ mount, page }) => {
  await stubNoFeatureBoard(page, BOARD);
  await stubSprintsOff(page);
  await mount(<NoFeatureBoardSlot project={PROJECT} />, route);

  await expect(page.getByTestId(boardIds.title)).toHaveText('No Feature');
  const loose = page.locator(`[data-testid="${ids.lane}"][data-row="unparented"]`).first();
  await expect(loose.getByTestId(ids.rowTitle)).toHaveText('Loose tasks');
  await expect(loose.getByTestId(ids.rowCount)).toHaveText('2 tasks');
  await expect(card(page, 'SHIP-182')).toBeVisible();
  expect(await overflow(page)).toBeLessThanOrEqual(0);
});

test('NoFeatureBoardPhone_WhenHundredsOfClosedRows_ShouldShowThemAsLines', async ({
  mount,
  page,
}) => {
  await stubNoFeatureBoard(page, longBoard(300));
  await stubSprintsOff(page);
  await mount(<NoFeatureBoardSlot project={PROJECT} />, route);

  await expect(card(page, 'SHIP-182')).toBeVisible();
  await expect(page.getByTestId(ids.closedLine).first()).toBeVisible();
  expect(await overflow(page)).toBeLessThanOrEqual(0);
});

test('NoFeatureBoardPhone_WhenMovingATaskToAStory_ShouldOfferNoParentAndNameNoSprint', async ({
  mount,
  page,
}) => {
  const server = await stubNoFeatureBoard(page, BOARD);
  await stubSprintsOff(page);
  await mount(<NoFeatureBoardSlot project={PROJECT} />, route);

  await card(page, 'SHIP-182').getByTestId(ids.cardActions).tap();
  await page.getByTestId(touchTestIds.sheet).getByText('Move to another story').tap();

  const sheet = page.getByTestId(touchTestIds.sheet);
  await expect(sheet.getByTestId(ids.storyNoParent)).toContainText('Goes with the loose tasks');
  await expect(sheet.getByTestId(ids.storyOption)).toContainText('SHIP-190 · New');
  await expect(sheet).not.toContainText(/sprint/i);
  // It is loose already: choosing No parent sends nothing.
  await sheet.getByTestId(ids.storyNoParent).tap();
  await expect(sheet).toHaveCount(0);
  expect(server.noFeatureMoves).toHaveLength(0);
});

test('FeatureBoardPhone_WhenSprintsAreOff_ShouldNameNoSprintInTheStoryPicker', async ({
  mount,
  page,
}) => {
  await stubFeatureBoard(page, FEATURE_VIEW);
  await stubSprintsOff(page);
  await mount(<FeatureBoardSlot project={PROJECT} itemKey={FEATURE_KEY} />, {
    hooksConfig: { route: `/p/SHIP/items/${FEATURE_KEY}/board` },
  });

  await card(page, 'SHIP-173').getByTestId(ids.cardActions).tap();
  await page.getByTestId(touchTestIds.sheet).getByText('Move to another story').tap();

  const sheet = page.getByTestId(touchTestIds.sheet);
  await expect(sheet.getByTestId(ids.storyOption)).toContainText('SHIP-141 · Active');
  await expect(sheet).not.toContainText(/sprint|Backlog/i);
  await expect(sheet.getByTestId(ids.storyNoParent)).toHaveCount(0);
});
