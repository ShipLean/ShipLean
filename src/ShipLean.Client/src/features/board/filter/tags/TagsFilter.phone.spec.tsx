import { expect, test } from '@playwright/experimental-ct-react';
import { BoardHarness } from '../../ct/BoardHarness';
import { stubBoard } from '../../ct/stubApi';
import { filteredByTags, taggedFeatures } from '../../ct/taggedBoard';
import { boardTestIds as ids } from '../../testIds';

const features = { hooksConfig: { route: '/p/SHIP/boards/features' } };

test('TagsFilter_WhenInTheSheet_ShouldShowThePanelAndCountCards', async ({ mount, page }) => {
  const server = await stubBoard(page, (search) => filteredByTags(taggedFeatures(), search), {
    level: 'features',
  });
  await mount(<BoardHarness level="features" />, features);
  await page.getByTestId(ids.filterToggle).click();
  const sheet = page.getByTestId(ids.filterSheet);

  // The panel stands open under its own label, with no button to open it.
  await expect(sheet.getByTestId(ids.tagsMenu)).toBeVisible();
  await expect(sheet.getByTestId(ids.tagsLabel)).toHaveText('Tags');
  await expect(sheet.getByTestId(ids.tagsOpen)).toHaveCount(0);
  await expect(sheet.getByTestId(ids.tagsCount)).toHaveText('25 tags on this board');

  await sheet
    .getByTestId(ids.tagsOption)
    .filter({ hasText: /^design\d+$/ })
    .click();
  await sheet
    .getByTestId(ids.tagsOption)
    .filter({ hasText: /^mobile\d+$/ })
    .click();

  await expect.poll(() => server.reads.at(-1)).toBe('?tag=design&tag=mobile');
  await expect(sheet.getByTestId(ids.tagsCount)).toHaveText('6 of 16 cards');
  await expect(sheet.getByTestId(ids.filterCount)).toHaveText(/Showing 6 of 16 cards/);
  await expect(sheet.getByTestId(ids.tagsMenu)).toBeVisible();

  // Every row and button of the panel can be tapped (at least 32 px high).
  await sheet.getByTestId(ids.tagsGroup).click();
  const targets = [
    sheet.getByTestId(ids.tagsFind),
    sheet.getByTestId(ids.tagsMatch),
    sheet.getByTestId(ids.tagsUntagged),
    sheet.getByTestId(ids.tagsOption),
    sheet.getByTestId(ids.tagsGroup),
    sheet.getByTestId(ids.tagsClear),
  ];
  for (const target of targets) {
    const count = await target.count();
    expect(count).toBeGreaterThan(0);
    for (let at = 0; at < count; at += 1) {
      const box = (await target.nth(at).boundingBox())!;
      expect(box.height).toBeGreaterThanOrEqual(32);
    }
  }

  // The sheet's own Clear empties the tags too, and Show cards closes the sheet.
  await page.getByTestId(ids.filterClear).click();
  await expect.poll(() => server.reads.at(-1)).toBe('');
  await page.getByTestId(ids.filterShow).click();
  await expect(page.getByTestId(ids.filterSheet)).toHaveCount(0);
});

test('TagsFilter_WhenEscapePressedInTheSheet_ShouldCloseTheSheet', async ({ mount, page }) => {
  await stubBoard(page, (search) => filteredByTags(taggedFeatures(), search), {
    level: 'features',
  });
  await mount(<BoardHarness level="features" />, features);
  await page.getByTestId(ids.filterToggle).click();
  await expect(page.getByTestId(ids.filterSheet)).toBeVisible();

  await page.getByTestId(ids.tagsFind).focus();
  await page.keyboard.press('Escape');
  await expect(page.getByTestId(ids.filterSheet)).toHaveCount(0);
});

test('TagsFilter_WhenClearTagsIsTappedInTheSheet_ShouldNotMoveTheFocusToFindATag', async ({
  mount,
  page,
}) => {
  await stubBoard(page, (search) => filteredByTags(taggedFeatures(), search), {
    level: 'features',
  });
  await mount(<BoardHarness level="features" />, features);
  await page.getByTestId(ids.filterToggle).click();
  const sheet = page.getByTestId(ids.filterSheet);
  await sheet
    .getByTestId(ids.tagsOption)
    .filter({ hasText: /^design\d+$/ })
    .click();
  await expect(sheet.getByTestId(ids.tagsClear)).toBeEnabled();

  await sheet.getByTestId(ids.tagsClear).click();

  await expect(sheet.getByTestId(ids.tagsClear)).toBeDisabled();
  await expect(sheet.getByTestId(ids.tagsFind)).not.toBeFocused();
});
