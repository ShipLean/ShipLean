import { expect, test } from '@playwright/experimental-ct-react';
import { touchTestIds } from '../../../touch/testIds';
import { BoardHarness } from '../ct/BoardHarness';
import { stubBoard } from '../ct/stubApi';
import { taggedFeatures } from '../ct/taggedBoard';
import { boardTestIds as ids } from '../testIds';

test('TagsSwitch_WhenTickedInTheMoreSheet_ShouldShowTagsAndKeepTheSheetOpen', async ({
  mount,
  page,
}) => {
  const base = taggedFeatures();
  const server = await stubBoard(
    page,
    { ...base, cardFields: base.cardFields.map((field) => ({ ...field, showTags: false })) },
    { level: 'features' },
  );
  await mount(<BoardHarness level="features" />, {
    hooksConfig: { route: '/p/SHIP/boards/features' },
  });
  await expect(page.getByTestId(ids.card).first()).toBeVisible();
  await expect(page.getByTestId(ids.cardTag)).toHaveCount(0);

  await page.getByTestId(ids.toolbar).getByTestId(touchTestIds.moreButton).click();
  const box = page.getByTestId(ids.moreSheet).getByTestId(ids.displayTags);
  await expect(box).not.toBeChecked();
  const row = await page
    .getByTestId(ids.moreSheet)
    .locator('label')
    .filter({ hasText: 'Display tags' })
    .boundingBox();
  expect(row!.height).toBeGreaterThanOrEqual(32);

  await box.click();

  await expect
    .poll(() => server.preferenceWrites)
    .toEqual([{ key: 'view:board-tags:b-stories', value: 'on' }]);
  await expect(box).toBeChecked();
  await expect(page.getByTestId(ids.moreSheet)).toBeVisible();
  await expect(page.getByTestId(ids.cardTag).first()).toBeVisible();
});
