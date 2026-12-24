import { expect, test } from '@playwright/experimental-ct-react';
import { touchTestIds } from '../../../touch/testIds';
import { BoardHarness } from '../ct/BoardHarness';
import { stubBoard } from '../ct/stubApi';
import { storiesBoard } from '../ct/fixtures';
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

test('TagsSwitch_WhenCompactInTheMoreSheet_ShouldBeMutedAndSayWhy', async ({ mount, page }) => {
  await stubBoard(page, storiesBoard(), {
    preferences: { 'view:board-cards:b-stories': 'compact' },
  });
  await mount(<BoardHarness />, { hooksConfig: { route: '/p/SHIP/boards/stories' } });
  await expect(page.getByTestId(ids.card).first()).toBeVisible();

  await page.getByTestId(ids.toolbar).getByTestId(touchTestIds.moreButton).click();
  const sheet = page.getByTestId(ids.moreSheet);
  const row = sheet.locator('label').filter({ hasText: 'Display tags' });
  const box = row.getByTestId(ids.displayTags);
  await expect(box).toBeDisabled();
  await expect(box).toBeChecked();
  await expect(row.getByTestId(touchTestIds.actionSheetHint)).toHaveText(
    'Compact cards don’t show tags. Switch to Full cards.',
  );
  const colourOf = (label: string) =>
    sheet
      .locator('label')
      .filter({ hasText: label })
      .evaluate((el) => getComputedStyle(el).color);
  expect(await colourOf('Display tags')).not.toBe(await colourOf('Swimlanes'));
});

test('TagsSwitch_WhenInTheMoreSheet_ShouldDrawBothBoxesTwentyPixelsInTheAccent', async ({
  mount,
  page,
}) => {
  await stubBoard(page, storiesBoard());
  await mount(<BoardHarness />, { hooksConfig: { route: '/p/SHIP/boards/stories' } });
  await expect(page.getByTestId(ids.card).first()).toBeVisible();

  await page.getByTestId(ids.toolbar).getByTestId(touchTestIds.moreButton).click();
  const sheet = page.getByTestId(ids.moreSheet);
  const accent = await page.evaluate(() => {
    const probe = document.createElement('span');
    probe.style.color = 'var(--color-signal)';
    document.body.appendChild(probe);
    return getComputedStyle(probe).color;
  });
  for (const id of [ids.displayTags, ids.lanesToggle]) {
    const box = sheet.getByTestId(id);
    await expect(box).toBeVisible();
    const size = (await box.boundingBox())!;
    expect([size.width, size.height]).toEqual([20, 20]);
    expect(await box.evaluate((el) => getComputedStyle(el).accentColor)).toBe(accent);
  }
});
