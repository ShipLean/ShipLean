import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { BoardHarness } from '../ct/BoardHarness';
import { LocationProbe } from '../ct/LocationProbe';
import { stubBoard } from '../ct/stubApi';
import { filteredByTags, taggedFeatures } from '../ct/taggedBoard';
import { boardTestIds as ids } from '../testIds';

// On a phone a tag is too small to tap safely (D11): a tap anywhere on the card opens the item. Runs in the CT phone project.
const route = { hooksConfig: { route: '/p/SHIP/boards/features' } };

const cardKeyed = (page: Page, key: string) =>
  page
    .getByTestId(ids.card)
    .filter({ has: page.getByTestId(ids.cardKey).filter({ hasText: key }) });

test('CardTag_WhenTapped_ShouldOpenTheItemAndNotFilter', async ({ mount, page }) => {
  const server = await stubBoard(page, (search) => filteredByTags(taggedFeatures(), search), {
    level: 'features',
  });
  await mount(
    <>
      <BoardHarness level="features" />
      <LocationProbe />
    </>,
    route,
  );
  const tag = cardKeyed(page, 'SHIP-200').getByTestId(ids.cardTag).first();
  await expect(tag).toHaveText('design');
  expect(await tag.evaluate((node) => node.tagName)).toBe('SPAN');

  await tag.tap();

  await expect(page.getByTestId(ids.locationProbe)).toHaveText(
    '/p/SHIP/boards/features?item=SHIP-200',
  );
  expect(server.reads.every((read) => !read.includes('tag='))).toBe(true);
});
