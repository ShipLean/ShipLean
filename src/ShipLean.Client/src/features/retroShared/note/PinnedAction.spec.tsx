import { expect, test } from '@playwright/experimental-ct-react';
import { itemPeekTestIds } from '../../itemPeek/testIds';
import { retroActionRef } from '../../retros/ct/retroFixtures';
import { PinnedAction } from './PinnedAction';

const mountOptions = { hooksConfig: { route: '/p/SHIP/retros' } };

test('PinnedAction_WhenTheActionItemIsInAnotherProject_ShouldLinkToThatProject', async ({
  mount,
  page,
}) => {
  await mount(<PinnedAction action={{ ...retroActionRef, key: 'SHOP-9' }} />, mountOptions);
  await expect(page.getByTestId(itemPeekTestIds.link)).toHaveAttribute(
    'href',
    '/p/SHOP/items/SHOP-9',
  );
});
