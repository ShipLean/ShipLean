import { expect, test } from '@playwright/experimental-ct-react';
import { WorkItemFormHarness } from '../../workItem/ct/WorkItemFormHarness';
import { touchTestIds } from '../../../touch/testIds';
import { checkoutMeasure, measuredResult, stubMeasurePage } from '../ct/stubMeasurePage';
import { featureTestIds as ids } from '../testIds';

const route = { hooksConfig: { route: '/p/SHIP/items/SHIP-100' } };

const width = (node: Element) => node.scrollWidth - node.clientWidth;

test('MeasureSection_OnAPhone_ShouldShowTheResultWithNothingScrollingSideways', async ({
  mount,
  page,
}) => {
  await stubMeasurePage(page, { ...checkoutMeasure, result: measuredResult });
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await expect(screen.getByTestId(ids.measureChip)).toHaveText('Met');
  await expect(screen.getByTestId(ids.measureResult)).toContainText('measured 31 Jan');
  expect(await screen.getByTestId(ids.measure).evaluate(width)).toBe(0);
});

test('MeasureSection_OnAPhone_WhenEmpty_ShouldSayPlanningNeedsOne', async ({ mount, page }) => {
  await stubMeasurePage(page, null);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await expect(screen.getByTestId(ids.measureEmpty)).toBeVisible();
});

test('MeasureSection_OnAPhone_WhenCleared_ShouldSaveNull', async ({ mount, page }) => {
  const api = await stubMeasurePage(page, checkoutMeasure);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await screen.getByTestId(ids.measureEdit).click();
  for (const id of [
    ids.measureWhat,
    ids.measureToday,
    ids.measureTarget,
    ids.measureBy,
    ids.measureSource,
  ]) {
    await screen.getByTestId(id).fill('');
  }
  await page.getByTestId(touchTestIds.saveBarSave).tap();

  await expect.poll(() => api.patches[0]?.changes.measure).toEqual({ value: null });
});

test('MeasureSection_OnAPhone_WhenAPartIsRefused_ShouldShowItThereInOneColumn', async ({
  mount,
  page,
}) => {
  await stubMeasurePage(page, checkoutMeasure, () => ({
    status: 400,
    body: {
      error: "The measure's result needs the day it was read (on).",
      code: 'validation',
      field: 'measure.result.on',
    },
  }));
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await screen.getByTestId(ids.measureEdit).click();
  await screen.getByTestId(ids.measureValue).fill('24%');
  await page.getByTestId(touchTestIds.saveBarSave).tap();

  await expect(screen.getByTestId(ids.measureError)).toContainText('needs the day');
  await expect(screen.getByTestId(ids.measureOn)).toHaveAttribute('aria-invalid', 'true');
  const today = await screen.getByTestId(ids.measureToday).boundingBox();
  const target = await screen.getByTestId(ids.measureTarget).boundingBox();
  expect(target?.x).toBe(today?.x);
  expect(await screen.getByTestId(ids.measure).evaluate(width)).toBe(0);
});
