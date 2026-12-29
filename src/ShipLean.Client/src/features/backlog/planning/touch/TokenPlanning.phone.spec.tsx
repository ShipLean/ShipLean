import { expect, test } from '@playwright/experimental-ct-react';
import { componentTestIds } from '../../../../components/testIds';
import { touchTestIds } from '../../../../touch/testIds';
import { PROJECT } from '../../ct/fixtures';
import { stubBacklog } from '../../ct/stubApi';
import { backlogTestIds as ids } from '../../testIds';
import { PlanningMode } from '../PlanningMode';
import { tokenPlanningView } from '../tokenPlanningView';

const route = { hooksConfig: { route: '/p/SHIP/backlogs/stories?mode=planning' } };
const saved = { collapsedSections: [], forecast: true };
const action = (id: string) => `[data-action-id="${id}"]`;

test('TokenPlanning_AtTouch_ShouldShowTotalsInTheBlocks', async ({ mount, page }) => {
  await stubBacklog(page, tokenPlanningView(), { saved });
  await mount(<PlanningMode project={PROJECT} />, route);

  await expect(page.getByTestId(ids.planningSectionCount)).toHaveText([
    '1 item · 310k tokens',
    '1 item · 185k tokens',
    '0 items · 0 tokens',
    '3 items · 105k +1? tokens',
  ]);
  await expect(page.getByTestId(componentTestIds.capacityBar)).toHaveCount(0);
  await expect(page.getByTestId(ids.planningCommitted)).toHaveCount(0);
  await expect(page.getByTestId(ids.planningFree)).toHaveCount(0);
  await expect(page.getByTestId(ids.planningOver)).toHaveCount(0);
  await expect(page.getByTestId(ids.planningVelocity)).toHaveCount(0);
  await expect(page.getByTestId(ids.touchRowForecast)).toHaveCount(0);
  await expect(page.getByTestId(ids.pullSum)).toHaveText('0 tokens');
  await page.getByTestId(ids.pullDown).tap();
  await page.getByTestId(ids.pullDown).tap();
  await expect(page.getByTestId(ids.pullContent)).toContainText('2 items · 105k +1? tokens, into');
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    ),
  ).toBe(0);
});

test('TokenPlanning_AtTouch_MoreSheets_ShouldHaveNoForecastVelocityOrCapacity', async ({
  mount,
  page,
}) => {
  await stubBacklog(page, tokenPlanningView(), { saved });
  await mount(<PlanningMode project={PROJECT} />, route);

  await page.getByTestId(ids.toolbarRow).getByTestId(touchTestIds.moreButton).tap();
  await expect(page.locator(action('create-sprint'))).toBeVisible();
  await expect(page.locator(action('forecast'))).toHaveCount(0);
  await expect(page.locator(action('override-velocity'))).toHaveCount(0);
  await page.getByTestId(touchTestIds.sheetClose).tap();

  await page.getByTestId(ids.planningSection).nth(1).getByTestId(touchTestIds.moreButton).tap();
  await expect(page.locator(action('open-sprint'))).toBeVisible();
  await expect(page.locator(action('capacity'))).toHaveCount(0);
});
