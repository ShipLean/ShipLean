import { expect, test } from '@playwright/experimental-ct-react';
import { BoardHarness } from '../ct/BoardHarness';
import { storiesBoard } from '../ct/fixtures';
import { stubBoard } from '../ct/stubApi';
import { filteredByTags, taggedFeatures } from '../ct/taggedBoard';
import { boardTestIds as ids } from '../testIds';

const features = { hooksConfig: { route: '/p/SHIP/boards/features' } };
const SENTENCE = /^\d+ cards hidden by the filter · WIP counts include hidden cards$/;

for (const width of [1280, 1366]) {
  test(`FilterNote_WhenTheFirstTagIsPickedAt${width}_ShouldNotWrapTheToolbar`, async ({
    mount,
    page,
  }) => {
    await page.setViewportSize({ width, height: 800 });
    await stubBoard(page, (search) => filteredByTags(taggedFeatures(), search), {
      level: 'features',
    });
    // The app's side navigation and page padding take 248 px, so the board has that much less than the window.
    await mount(
      <div style={{ width: width - 248 }}>
        <BoardHarness level="features" />
      </div>,
      features,
    );
    const toolbar = page.getByTestId(ids.toolbar);
    await expect(page.getByTestId(ids.card).first()).toBeVisible();
    const before = (await toolbar.boundingBox())!.height;

    await page
      .getByTestId(ids.cardTag)
      .filter({ hasText: /^design$/ })
      .first()
      .click();
    const note = page.getByTestId(ids.filterNote);
    await expect(note).toBeVisible();

    expect((await toolbar.boundingBox())!.height).toBe(before);
    // The whole sentence stays in the title and for a screen reader, once.
    await expect(note).toHaveAttribute('title', SENTENCE);
    await expect(note.locator('.sr-only')).toHaveText(SENTENCE);
    await expect(note.locator('.hidden')).toBeHidden();
  });
}

test('FilterNote_WhenTheWindowIs1440Wide_ShouldShowTheWholeSentence', async ({ mount, page }) => {
  await page.setViewportSize({ width: 1440, height: 800 });
  await stubBoard(page, (search) => filteredByTags(taggedFeatures(), search), {
    level: 'features',
  });
  await mount(<BoardHarness level="features" />, features);
  await page
    .getByTestId(ids.cardTag)
    .filter({ hasText: /^design$/ })
    .first()
    .click();
  await expect(page.getByTestId(ids.filterNote).locator('[aria-hidden="true"]')).toContainText(
    'cards hidden by the filter · WIP counts include hidden cards',
  );
  await expect(page.getByTestId(ids.filterNote).locator('.hidden')).toBeVisible();
});

test('SwitchGap_WhenOnStories_ShouldSetSwimlanesApartFromDisplayTags', async ({ mount, page }) => {
  await page.setViewportSize({ width: 1440, height: 800 });
  await stubBoard(page, storiesBoard());
  await mount(<BoardHarness />, { hooksConfig: { route: '/p/SHIP/boards/stories' } });
  const lanes = page.getByTestId(ids.lanesToggle);
  await expect(lanes).toBeVisible();

  const { between, inside } = await page.evaluate(
    ([tagsId, lanesId]) => {
      const q = (id: string) => document.querySelector<HTMLElement>(`[data-testid="${id}"]`)!;
      const textEnd = (label: HTMLElement) => {
        const range = document.createRange();
        range.selectNodeContents(label.lastChild!);
        return range.getBoundingClientRect();
      };
      const tagsText = textEnd(q(tagsId).closest('label')!);
      const box = q(lanesId).getBoundingClientRect();
      const lanesText = textEnd(q(lanesId).closest('label')!);
      return { between: box.left - tagsText.right, inside: lanesText.left - box.right };
    },
    [ids.displayTags, ids.lanesToggle],
  );
  expect(between).toBeGreaterThanOrEqual(14);
  expect(between).toBeGreaterThan(inside * 2);
});
