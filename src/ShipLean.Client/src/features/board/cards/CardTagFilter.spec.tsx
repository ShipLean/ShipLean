import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { BoardHarness } from '../ct/BoardHarness';
import { GridHarness } from '../ct/GridHarness';
import { LocationProbe } from '../ct/LocationProbe';
import { stubBoard } from '../ct/stubApi';
import { filteredByTags, taggedFeatures } from '../ct/taggedBoard';
import { Card } from './Card';
import { PROJECT, SETTINGS, card } from '../ct/fixtures';
import { boardTestIds as ids } from '../testIds';

// Clicking a tag on a card filters the board by it (D6). The phone half is in CardTagFilter.phone.spec.tsx.
const route = { hooksConfig: { route: '/p/SHIP/boards/features' } };
const LONG = 'branch:feat/1626-mobile-design-gaps';

async function stubUsage(page: Page) {
  const posted: unknown[] = [];
  await page.route('**/api/projects/p1/usage/board-tag-filtered', (stub) => {
    posted.push(stub.request().postDataJSON());
    return stub.fulfill({ status: 204 });
  });
  return posted;
}

async function mountBoard(
  mount: (node: React.JSX.Element, options: typeof route) => Promise<unknown>,
  page: Page,
) {
  const posted = await stubUsage(page);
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
  return { server, posted };
}

const cardKeyed = (page: Page, key: string) =>
  page
    .getByTestId(ids.card)
    .filter({ has: page.getByTestId(ids.cardKey).filter({ hasText: key }) });
const tagOn = (page: Page, key: string, name: string) =>
  cardKeyed(page, key).getByTestId(ids.cardTag).filter({ hasText: name }).first();

test('CardTag_WhenClicked_ShouldFilterByItAndOpenTheBar', async ({ mount, page }) => {
  const { server, posted } = await mountBoard(mount, page);
  await expect(page.getByTestId(ids.filterBar)).toBeHidden();

  await tagOn(page, 'SHIP-200', 'mobile').click();

  await expect.poll(() => server.reads.at(-1)).toBe('?tag=mobile');
  await expect(page.getByTestId(ids.filterBar)).toBeVisible();
  await expect(tagOn(page, 'SHIP-201', 'mobile')).toHaveAttribute('aria-pressed', 'true');
  await expect(tagOn(page, 'SHIP-200', 'design')).toHaveAttribute('aria-pressed', 'false');
  await expect(tagOn(page, 'SHIP-200', 'mobile')).toHaveAttribute('title', 'Filter by mobile');
  await expect(cardKeyed(page, 'SHIP-202')).toHaveCount(0);
  await expect.poll(() => posted).toEqual([{ level: 'features', from: 'card' }]);
});

test('CardTag_WhenClickedAgain_ShouldTakeItOff', async ({ mount, page }) => {
  const { server, posted } = await mountBoard(mount, page);
  await tagOn(page, 'SHIP-200', 'mobile').click();
  await expect(cardKeyed(page, 'SHIP-202')).toHaveCount(0);

  await tagOn(page, 'SHIP-200', 'mobile').click();

  await expect.poll(() => server.reads.at(-1)).toBe('');
  await expect(cardKeyed(page, 'SHIP-202')).toHaveCount(1);
  await expect(tagOn(page, 'SHIP-200', 'mobile')).toHaveAttribute('aria-pressed', 'false');
  expect(posted).toHaveLength(1);
});

test('CardTag_WhenPickedInAnotherCase_ShouldBeMarked', async ({ mount, page }) => {
  await mount(
    <GridHarness
      view={taggedFeatures()}
      level="features"
      tags={{ picked: ['MOBILE'], onClick: () => undefined }}
    />,
  );

  await expect(tagOn(page, 'SHIP-200', 'mobile')).toHaveAttribute('aria-pressed', 'true');
  await expect(tagOn(page, 'SHIP-200', 'design')).toHaveAttribute('aria-pressed', 'false');
});

test('CardTag_WhenClicked_ShouldNotOpenTheItem', async ({ mount, page }) => {
  await mountBoard(mount, page);

  await tagOn(page, 'SHIP-200', 'design').click();

  await expect(page.getByTestId(ids.filterBar)).toBeVisible();
  // The filter is in the address and no item is.
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(
    '/p/SHIP/boards/features?tag=design',
  );
});

test('CardTag_WhenDragged_ShouldMoveTheCardAndNotFilter', async ({ mount, page }) => {
  const { server, posted } = await mountBoard(mount, page);
  const from = (await tagOn(page, 'SHIP-200', 'design').boundingBox())!;
  const to = (await page.getByTestId(ids.cell).nth(1).boundingBox())!;
  const startX = from.x + from.width / 2;
  const startY = from.y + from.height / 2;
  await page.mouse.move(startX, startY);
  await page.mouse.down();
  await page.mouse.move(startX + 6, startY + 6, { steps: 4 });
  await page.mouse.move(to.x + to.width / 2, to.y + 40, { steps: 12 });
  await page.mouse.up();

  await expect.poll(() => server.moves.length).toBe(1);
  await expect(page.getByTestId(ids.filterBar)).toBeHidden();
  await expect(tagOn(page, 'SHIP-200', 'design')).toHaveAttribute('aria-pressed', 'false');
  expect(server.reads.every((read) => !read.includes('tag='))).toBe(true);
  expect(posted).toHaveLength(0);
});

test('CardTag_WhenDraggedAndDroppedOnTheSameCard_ShouldNotFilterOrOpenTheItem', async ({
  mount,
  page,
}) => {
  const { server, posted } = await mountBoard(mount, page);
  const tag = tagOn(page, 'SHIP-200', 'design');
  const from = (await tag.boundingBox())!;
  const startX = from.x + from.width / 2;
  const startY = from.y + from.height / 2;
  await page.mouse.move(startX, startY);
  await page.mouse.down();
  await page.mouse.move(startX + 12, startY + 30, { steps: 6 });
  await page.mouse.move(startX, startY, { steps: 6 });
  await page.mouse.up();

  await expect(page.getByTestId(ids.filterBar)).toBeHidden();
  await expect(tag).toHaveAttribute('aria-pressed', 'false');
  await expect(page.getByTestId(ids.locationProbe)).toHaveText('/p/SHIP/boards/features');
  expect(server.reads.every((read) => !read.includes('tag='))).toBe(true);
  expect(posted).toHaveLength(0);
});

test('CardTag_WhenSpacePressedOnIt_ShouldFilterOnceAndNotPickUpOrOpenTheCard', async ({
  mount,
  page,
}) => {
  const { server, posted } = await mountBoard(mount, page);

  await tagOn(page, 'SHIP-200', 'design').focus();
  await page.keyboard.press('Space');

  await expect.poll(() => server.reads.at(-1)).toBe('?tag=design');
  await expect(page.getByTestId(ids.filterBar)).toBeVisible();
  // The filter is in the address and no item is.
  await expect(page.getByTestId(ids.locationProbe)).toHaveText(
    '/p/SHIP/boards/features?tag=design',
  );
  // One change to the filter: one read with the tag, one usage event, and the card was not lifted to move.
  expect(server.reads.filter((read) => read.includes('tag='))).toHaveLength(1);
  expect(posted).toHaveLength(1);
  expect(server.moves).toHaveLength(0);
  await expect(tagOn(page, 'SHIP-200', 'design')).toHaveAttribute('aria-pressed', 'true');
});

test('CardTag_WhenStoredWithOuterSpaces_ShouldBeMarkedAndToggledByItsTrimmedName', async ({
  mount,
  page,
}) => {
  const view = taggedFeatures();
  const cards = view.lanes[0].cells[0].cards;
  cards[1].tags = cards[1].tags.map((tag) =>
    tag.name === 'mobile' ? { ...tag, name: 'mobile ' } : tag,
  );
  const posted = await stubUsage(page);
  const server = await stubBoard(page, view, { level: 'features' });
  await mount(<BoardHarness level="features" />, route);
  const spaced = cardKeyed(page, 'SHIP-201')
    .getByTestId(ids.cardTag)
    .filter({ hasText: /^mobile\s*$/ });
  const plain = tagOn(page, 'SHIP-200', 'mobile');
  await expect(spaced).toHaveAttribute('title', 'Filter by mobile');

  await spaced.click();

  await expect.poll(() => server.reads.at(-1)).toBe('?tag=mobile');
  await expect(spaced).toHaveAttribute('aria-pressed', 'true');
  await expect(plain).toHaveAttribute('aria-pressed', 'true');

  await plain.click();

  await expect.poll(() => server.reads.at(-1)).toBe('');
  await expect(spaced).toHaveAttribute('aria-pressed', 'false');
  await expect(plain).toHaveAttribute('aria-pressed', 'false');
  expect(posted).toHaveLength(1);
});

test('CardTag_WhenEnterPressedOnIt_ShouldFilter', async ({ mount, page }) => {
  const { server } = await mountBoard(mount, page);

  await tagOn(page, 'SHIP-200', 'design').focus();
  await page.keyboard.press('Enter');

  await expect.poll(() => server.reads.at(-1)).toBe('?tag=design');
  await expect(page.getByTestId(ids.filterBar)).toBeVisible();
});

test('CardTag_WhenAltArrowPressedOnIt_ShouldMoveTheCard', async ({ mount, page }) => {
  const { server } = await mountBoard(mount, page);

  await tagOn(page, 'SHIP-200', 'design').focus();
  await page.keyboard.press('Alt+ArrowRight');

  await expect.poll(() => server.moves.length).toBe(1);
  expect(server.reads.every((read) => !read.includes('tag='))).toBe(true);
});

test('CardTag_WhenLongerThanTheCard_ShouldStayInside', async ({ mount, page }) => {
  const view = taggedFeatures();
  const wide = `${LONG}-and-a-name-that-no-card-can-hold-in-one-line-of-text`;
  const first = view.lanes[0].cells[0].cards[0];
  first.tags = [...first.tags, { name: wide, colour: null }];
  await mount(<GridHarness view={view} level="features" tags={{ onClick: () => undefined }} />);

  const tag = tagOn(page, 'SHIP-200', wide);
  const inside = (await tag.boundingBox())!;
  const frame = (await cardKeyed(page, 'SHIP-200').boundingBox())!;
  expect(inside.x + inside.width).toBeLessThanOrEqual(frame.x + frame.width);
  await expect(tag).toHaveAttribute('title', `Filter by ${wide}`);
  await expect(tag).toHaveCSS('text-overflow', 'ellipsis');
  expect(await tag.evaluate((node) => node.scrollWidth > node.clientWidth)).toBe(true);
});

test('CardTag_WhenPicked_ShouldKeepItsSize', async ({ mount, page }) => {
  await mountBoard(mount, page);
  const sizes = () =>
    cardKeyed(page, 'SHIP-200')
      .getByTestId(ids.cardTag)
      .evaluateAll((nodes) =>
        nodes.map((node) => {
          const box = node.getBoundingClientRect();
          return [box.width, box.height];
        }),
      );
  await expect(cardKeyed(page, 'SHIP-200').getByTestId(ids.cardTag)).toHaveCount(4);
  const before = await sizes();

  await tagOn(page, 'SHIP-200', 'design').click();
  await tagOn(page, 'SHIP-200', LONG).click();
  await expect(tagOn(page, 'SHIP-200', LONG)).toHaveAttribute('aria-pressed', 'true');
  await page.mouse.move(0, 0);

  expect(await sizes()).toEqual(before);
});

test('CardTag_WhenDrawnInBoardSettings_ShouldBePlainText', async ({ mount, page }) => {
  await mount(
    <Card
      card={card({ key: 'SHIP-1', title: 'Preview', tags: [{ name: 'design', colour: null }] })}
      projectKey={PROJECT.key}
      level="stories"
      compact={false}
      settings={SETTINGS}
      inDone={false}
      linkTitle={false}
    />,
    route,
  );

  const tag = page.getByTestId(ids.cardTag);
  await expect(tag).toHaveText('design');
  expect(await tag.evaluate((node) => node.tagName)).toBe('SPAN');
});
