import { expect } from '@playwright/experimental-ct-react';
import { stubBoard } from '../../features/board/ct/stubApi';
import { filteredByTags, taggedFeatures } from '../../features/board/ct/taggedBoard';
import { boardTestIds as ids } from '../../features/board/testIds';
import { touchTestIds } from '../../touch/testIds';
import { stubShell } from './shellStub';
import type { Page } from './shoot';
import { phonePageShots } from './shootPhone';

// The phone's two states of the board tags design (SHIP-2838): the Filter sheet with two tags picked, and the More sheet
// with Display tags, as whole pages at 390px. Regenerate with
// scripts/update-page-shots.sh src/pages/screenshots/boardTags.phone.spec.tsx.

const arrange = async (page: Page) => {
  await stubShell(page);
  await stubBoard(page, (search) => filteredByTags(taggedFeatures(), search), {
    level: 'features',
  });
};

phonePageShots([
  {
    name: 'board-tags-filter-sheet',
    route: '/p/SHIP/boards/features',
    shell: true,
    arrange,
    ready: (page) => expect(page.getByTestId(ids.card).first()).toBeVisible(),
    act: async (page) => {
      await page.getByTestId(ids.filterToggle).tap();
      const sheet = page.getByTestId(ids.filterSheet);
      await expect(sheet.getByTestId(ids.tagsMenu)).toBeVisible();
      await sheet
        .getByTestId(ids.tagsOption)
        .filter({ hasText: /^design\d+$/ })
        .tap();
      await sheet
        .getByTestId(ids.tagsOption)
        .filter({ hasText: /^mobile\d+$/ })
        .tap();
      await expect(sheet.getByTestId(ids.tagsCount)).toHaveText('6 of 16 cards');
      await expect(sheet.getByTestId(ids.filterCount)).toHaveText(/Showing 6 of 16 cards/);
    },
  },
  {
    name: 'board-tags-more-sheet',
    route: '/p/SHIP/boards/features',
    shell: true,
    arrange,
    ready: (page) => expect(page.getByTestId(ids.card).first()).toBeVisible(),
    act: async (page) => {
      await page.getByTestId(ids.toolbar).getByTestId(touchTestIds.moreButton).tap();
      const sheet = page.getByTestId(ids.moreSheet);
      await expect(sheet).toBeVisible();
      await expect(sheet.getByTestId(ids.displayTags)).toBeChecked();
    },
  },
]);
