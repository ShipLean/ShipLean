import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../AppRoutes';
import { stubBoard } from '../../features/board/ct/stubApi';
import { filteredByTags, taggedFeatures } from '../../features/board/ct/taggedBoard';
import { boardTestIds as ids } from '../../features/board/testIds';
import { realtimeTestIds } from '../../features/realtime/testIds';
import { stubShell } from './shellStub';
import { pageShots, type Page, type PageShot } from './shoot';

// The nine states of the board tags design (SHIP-2838) as whole pages at 1440px: tags on, tags off, Compact, the Tags menu
// on Any and on All, a tag clicked on a card, and no match. Every state is asserted before its picture is taken, so none
// shows a half-applied filter. The phone's two states are in boardTags.phone.spec.tsx. Regenerate with
// scripts/update-page-shots.sh src/pages/screenshots/boardTags.spec.tsx.

const CARDS = 'view:board-cards:b-stories';
const TAGS = 'view:board-tags:b-stories';

const arrangeWith =
  (preferences: Record<string, unknown> = {}) =>
  async (page: Page) => {
    await stubShell(page);
    await stubBoard(page, (search) => filteredByTags(taggedFeatures(), search), {
      level: 'features',
      preferences,
    });
  };
const route = '/p/SHIP/boards/features';
const cards = (page: Page) => page.getByTestId(ids.card);
const ready = (page: Page) => expect(cards(page)).toHaveCount(16);
const row = (page: Page, name: string) =>
  page.getByTestId(ids.tagsOption).filter({ hasText: new RegExp(`^${name}\\d+$`) });
const openMenu = async (page: Page) => {
  await page.getByTestId(ids.filterToggle).click();
  await page.getByTestId(ids.tagsOpen).click();
  await expect(page.getByTestId(ids.tagsMenu)).toBeVisible();
};

// Tags off and Compact are shown in light only: they add no colour of their own, so light is enough.
const LIGHT_ONLY: PageShot[] = [
  {
    name: 'board-tags-off',
    route,
    shell: true,
    arrange: arrangeWith({ [TAGS]: 'off' }),
    ready,
    act: async (page) => {
      await expect(page.getByTestId(ids.displayTags)).not.toBeChecked();
      await expect(page.getByTestId(ids.cardTag)).toHaveCount(0);
    },
  },
  {
    name: 'board-tags-compact',
    route,
    shell: true,
    arrange: arrangeWith({ [CARDS]: 'compact' }),
    ready,
    act: async (page) => {
      await expect(cards(page).first()).toHaveAttribute('data-compact', 'true');
      await expect(page.getByTestId(ids.displayTags)).toBeDisabled();
      await expect(page.getByTestId(ids.cardTag)).toHaveCount(0);
    },
  },
];

for (const shot of LIGHT_ONLY) {
  test(`Page_WhenOpened_ShouldMatchItsScreenshot_${shot.name}_light`, async ({ mount, page }) => {
    await page.setViewportSize({ width: 1440, height: 900 });
    await page.emulateMedia({ colorScheme: 'light', reducedMotion: 'reduce' });
    await shot.arrange(page);
    await mount(<AppRoutes />, { hooksConfig: { route: shot.route } });
    await shot.ready(page);
    await shot.act?.(page);
    const liveDot = page.getByTestId(realtimeTestIds.liveDot);
    await expect(liveDot).toHaveAttribute('data-state', 'offline');
    await expect(page).toHaveScreenshot(`${shot.name}.light.png`, {
      animations: 'disabled',
      mask: [liveDot],
    });
  });
}

pageShots([
  {
    name: 'board-tags-on',
    route,
    shell: true,
    arrange: arrangeWith(),
    ready,
    act: async (page) => {
      await expect(page.getByTestId(ids.displayTags)).toBeChecked();
      await expect(page.getByTestId(ids.cardTag).first()).toBeVisible();
    },
  },
  {
    name: 'board-tags-menu-any',
    route,
    shell: true,
    arrange: arrangeWith(),
    ready,
    act: async (page) => {
      await openMenu(page);
      await row(page, 'design').click();
      await row(page, 'mobile').click();
      await expect(page.getByTestId(ids.tagsOpen)).toHaveText('Tags: design +1 ▾');
      await expect(page.getByTestId(ids.tagsCount)).toHaveText('6 of 16 cards');
      await expect(cards(page)).toHaveCount(6);
      await expect(page.getByTestId(ids.filterToggle)).toHaveText('Filter (1)');
    },
  },
  {
    name: 'board-tags-menu-all',
    route,
    shell: true,
    arrange: arrangeWith(),
    ready,
    act: async (page) => {
      await openMenu(page);
      await page.getByTestId(ids.tagsMatch).filter({ hasText: 'All' }).click();
      await row(page, 'design').click();
      await row(page, 'mobile').click();
      await expect(page.getByTestId(ids.tagsOpen)).toHaveText('Tags: design +1 ▾');
      await expect(page.getByTestId(ids.tagsMatch).filter({ hasText: 'All' })).toHaveAttribute(
        'aria-pressed',
        'true',
      );
      await expect(page.getByTestId(ids.tagsCount)).toHaveText('3 of 16 cards');
      await expect(cards(page)).toHaveCount(3);
    },
  },
  {
    name: 'board-tags-clicked',
    route,
    shell: true,
    arrange: arrangeWith(),
    ready,
    act: async (page) => {
      await page
        .getByTestId(ids.cardTag)
        .filter({ hasText: /^design$/ })
        .first()
        .click();
      await expect(cards(page)).toHaveCount(5);
      await expect(page.getByTestId(ids.tagsOpen)).toHaveText('Tags: design ▾');
      await expect(page.getByTestId(ids.filterToggle)).toHaveText('Filter (1)');
      await expect(page.getByTestId(ids.filterNote)).toBeVisible();
    },
  },
  {
    name: 'board-tags-no-match',
    route,
    shell: true,
    arrange: arrangeWith(),
    ready,
    act: async (page) => {
      await openMenu(page);
      await row(page, 'design').click();
      await expect(page.getByTestId(ids.tagsOpen)).toHaveText('Tags: design ▾');
      await expect(cards(page)).toHaveCount(5);
      await page.getByTestId(ids.filterKeyword).fill('phone');
      await expect(page.getByTestId(ids.filterToggle)).toHaveText('Filter (2)');
      await page.getByTestId(ids.tagsOpen).click();
      await expect(page.getByTestId(ids.tagsMenu)).toHaveCount(0);
      await expect(page.getByTestId(ids.tagsOpen)).toHaveText('Tags: design ▾');
      await expect(cards(page)).toHaveCount(0);
      await expect(page.getByTestId(ids.noMatch)).toBeVisible();
      await expect(page.getByTestId(ids.noMatchClear)).toBeVisible();
    },
  },
]);
