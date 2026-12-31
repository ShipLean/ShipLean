import { expect, test } from '@playwright/experimental-ct-react';
import { retroItem } from '../ct/retroFixtures';
import { itemPeekTestIds } from '../../itemPeek/testIds';
import { retrosTestIds as ids } from '../testIds';
import { ItemRail } from './ItemRail';
import { stubSprintsOff } from '../../shell/shellFixtures';

const mountOptions = { hooksConfig: { route: '/p/SHIP/retros/items/SHIP-180' } };

test('ItemRail_WhenOpened_ShouldListActionItemsAndCompiledFrom', async ({ mount, page }) => {
  await mount(<ItemRail projectKey="SHIP" item={retroItem} />, mountOptions);
  const actions = page.getByTestId(ids.retroItemRailActions);
  for (const action of retroItem.actions) {
    const row = actions.locator(`div[data-item-key="${action.key}"]`);
    await expect(row).toContainText(action.title);
    await expect(row).toContainText(action.state.name);
    await expect(row.locator('[data-planned]')).toContainText(action.sprint?.name ?? 'No sprint');
  }
  const compiled = page.getByTestId(ids.retroItemRailCompiled);
  for (const ref of retroItem.cards[0].compiledFrom) {
    await expect(compiled.getByRole('link', { name: `${ref.key} ${ref.title}` })).toHaveAttribute(
      'href',
      `/p/SHIP/retros/items/${ref.key}`,
    );
  }
  const writers = page.getByTestId(ids.retroItemRailWriters);
  await expect(writers).toContainText(retroItem.cards[0].author.agentName!);
  await expect(writers).toContainText('Conductor');
  await expect(writers).toContainText(retroItem.cards[0].createdAtLabel);
});

test('ItemRail_WhenThereAreNoActionsOrCompiledFrom_ShouldSayNoneAndOmitCompiledFrom', async ({
  mount,
  page,
}) => {
  const bare = {
    ...retroItem,
    actions: [],
    cards: retroItem.cards.map((card) => ({ ...card, compiledFrom: [] })),
  };
  await mount(<ItemRail projectKey="SHIP" item={bare} />, mountOptions);
  await expect(page.getByTestId(ids.retroItemRailActions)).toContainText('None yet.');
  await expect(page.getByTestId(ids.retroItemRailCompiled)).toHaveCount(0);
});

test('ItemRail_WhenAnActionItemIsInAnotherProject_ShouldLinkToThatProject', async ({
  mount,
  page,
}) => {
  const other = { ...retroItem.actions[0], key: 'SHOP-9' };
  await mount(
    <ItemRail projectKey="SHIP" item={{ ...retroItem, actions: [other] }} />,
    mountOptions,
  );
  await expect(
    page.getByTestId(ids.retroItemRailActions).getByTestId(itemPeekTestIds.link),
  ).toHaveAttribute('href', '/p/SHOP/items/SHOP-9');
});

test('ItemRail_WhenSprintsOff_ShouldSayNothingOfAMissingSprint', async ({ mount, page }) => {
  await stubSprintsOff(page);
  const [first, ...rest] = retroItem.cards;
  const item = {
    ...retroItem,
    cards: [
      { ...first!, sprint: { id: 'sp24', name: 'Sprint 24', status: 'current' as const } },
      ...rest.map((card) => ({ ...card, sprint: null })),
      { ...first!, id: 'no-sprint', sprint: null },
    ],
  };
  await mount(<ItemRail projectKey="SHIP" item={item} />, mountOptions);

  const actions = page.getByTestId(ids.retroItemRailActions);
  await expect(actions).toContainText('Each starts in New.');
  await expect(actions.locator('[data-planned]')).toHaveCount(0);
  const writers = page.getByTestId(ids.retroItemRailWriters);
  // The sprint a retro was written in is a record, and stays.
  await expect(writers).toContainText('Sprint 24');
  await expect(writers).not.toContainText('No sprint');
});
