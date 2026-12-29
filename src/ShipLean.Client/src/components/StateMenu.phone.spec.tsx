import { expect, test } from '@playwright/experimental-ct-react';
import { Sheet } from '../touch/Sheet';
import { touchTestIds } from '../touch/testIds';
import { StateMenu } from './StateMenu';
import { componentTestIds as ids } from './testIds';

const THEMES = ['light', 'dark'] as const;

// Given out of category order, as a project's states can be ordered.
const states = [
  { id: 'new', name: 'New', category: 'proposed' as const },
  { id: 'done', name: 'Closed', category: 'completed' as const },
  { id: 'active', name: 'Active', category: 'inProgress' as const },
  { id: 'ready', name: 'Ready', category: 'proposed' as const },
  { id: 'resolved', name: 'Resolved', category: 'resolved' as const },
  { id: 'removed', name: 'Removed', category: 'removed' as const },
];

test('StateMenu_ShouldGroupStatesByCategoryAndMarkTheCurrent', async ({ mount, page }) => {
  const picked: string[] = [];
  await mount(
    <Sheet open title="State" onClose={() => undefined}>
      <StateMenu
        states={states}
        currentId="active"
        onSelect={(id) => picked.push(id)}
        onClose={() => undefined}
      />
    </Sheet>,
  );
  const menu = page.getByTestId(ids.stateMenu);
  await expect(menu.getByTestId(touchTestIds.actionSheetGroup)).toHaveText([
    'Proposed',
    'In progress',
    'Resolved',
    'Completed',
    'Removed',
  ]);
  const options = menu.getByTestId(ids.stateMenuOption);
  await expect(options).toHaveText(['New', 'Ready', 'Active✓', 'Resolved', 'Closed', 'Removed']);
  await expect(options.nth(2)).toHaveAttribute('aria-current', 'true');
  await expect(options.nth(2)).toHaveAttribute('aria-selected', 'true');
  await expect(options.nth(0)).not.toHaveAttribute('aria-current');
  await expect(menu.getByTestId(touchTestIds.actionSheetFooter)).toHaveText(
    'States for each type are set per project in Settings. The colour follows the category.',
  );
  for (const box of await options.evaluateAll((els) =>
    els.map((el) => el.getBoundingClientRect().toJSON()),
  )) {
    expect(box.height).toBeGreaterThanOrEqual(32);
  }
  await options.nth(4).tap();
  expect(picked).toEqual(['done']);
});

test('StateMenu_WhenGivenSubtitleAndFooter_ShouldShowThemInsteadOfTheFootnote', async ({
  mount,
  page,
}) => {
  await mount(
    <Sheet open title="State" onClose={() => undefined}>
      <StateMenu
        states={states}
        currentId="new"
        title="State of SHIP-141"
        subtitle="Pay with saved card"
        footer="Closed moves it off the board."
        onSelect={() => undefined}
        onClose={() => undefined}
      />
    </Sheet>,
  );
  const menu = page.getByTestId(ids.stateMenu);
  await expect(menu).toHaveAccessibleName('State of SHIP-141');
  await expect(menu).toHaveAccessibleDescription('Pay with saved card');
  await expect(menu.getByTestId(touchTestIds.actionSheetFooter)).toHaveText(
    'Closed moves it off the board.',
  );
});

test('StateMenu_WhenArrowKeysUsedAtTouch_ShouldMarkTheHighlightedRow', async ({ mount, page }) => {
  const picked: string[] = [];
  await mount(
    <Sheet open title="State" onClose={() => undefined}>
      <StateMenu
        states={states}
        currentId="active"
        onSelect={(id) => picked.push(id)}
        onClose={() => undefined}
      />
    </Sheet>,
  );
  const menu = page.getByTestId(ids.stateMenu);
  await expect(menu).toBeFocused();
  await page.keyboard.press('ArrowDown');
  const options = menu.getByTestId(ids.stateMenuOption);
  // Active (index 2) is current; ArrowDown highlights Resolved (index 3), which gets the outline, not the current's tint.
  await expect(options.nth(3)).toHaveAttribute('data-active', 'true');
  await expect(menu).toHaveCSS('outline-style', 'solid');
  await expect(options.nth(3)).toHaveCSS('outline-style', 'solid');
  await expect(options.nth(2)).toHaveCSS('outline-style', 'none');
  const tint = await options.nth(2).evaluate((el) => getComputedStyle(el).backgroundColor);
  await expect(options.nth(3)).not.toHaveCSS('background-color', tint);
  await page.keyboard.press('Enter');
  expect(picked).toEqual(['resolved']);
});

for (const theme of THEMES) {
  test(`StateMenu_WhenInASheet_ShouldMatchItsScreenshot_state-menu-sheet_${theme}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
    await mount(
      <Sheet open title="State" onClose={() => undefined}>
        <StateMenu
          states={states}
          currentId="active"
          onSelect={() => undefined}
          onClose={() => undefined}
        />
      </Sheet>,
    );
    const sheet = page.getByTestId(touchTestIds.sheet);
    await expect(sheet.getByTestId(ids.stateMenuOption)).toHaveCount(6);
    // Mounted with no input, the list's script focus counts as keyboard focus and draws the keyboard highlight. On a
    // phone the sheet opens from a tap and shows none (item-state-sheet), so tap the title to shoot it as a phone sees it.
    await sheet.getByTestId(touchTestIds.sheetTitle).tap();
    await expect(sheet.getByTestId(ids.stateMenu)).not.toBeFocused();
    await expect(sheet).toHaveScreenshot(`state-menu-sheet.${theme}.png`, {
      animations: 'disabled',
    });
  });
}

test('StateMenu_WhenLockedAtTouch_ShouldShowTheNoteInTheSheet', async ({ mount, page }) => {
  const picked: string[] = [];
  const note = 'Locked while Claude works. Stop the agent to move it yourself.';
  await mount(
    <Sheet open title="State" onClose={() => undefined}>
      <StateMenu
        states={states}
        currentId="active"
        lockedNote={note}
        onSelect={(id) => picked.push(id)}
        onClose={() => undefined}
      />
    </Sheet>,
  );
  const menu = page.getByTestId(touchTestIds.sheet).getByTestId(ids.stateMenu);
  const shown = menu.getByTestId(ids.stateMenuLockedNote);
  await expect(shown).toHaveText(note);
  await expect(menu).toHaveAccessibleDescription(note);
  const options = menu.getByTestId(ids.stateMenuOption);
  await expect(options).toHaveCount(6);
  for (const option of await options.all()) {
    await expect(option).toHaveAttribute('aria-disabled', 'true');
  }
  expect((await shown.boundingBox())!.y).toBeLessThan((await options.nth(0).boundingBox())!.y);
  await options.nth(4).tap({ force: true });
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('Enter');
  expect(picked).toEqual([]);
});
