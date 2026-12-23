import { expect, test } from '@playwright/experimental-ct-react';
import { itemPeekTestIds } from '../itemPeek/testIds';
import { retroActionRef } from '../retros/ct/retroFixtures';
import { ActionChip } from './ActionChip';

const mountOptions = { hooksConfig: { route: '/p/SHIP/retros' } };

test('ActionChip_WhenTheActionItemIsInAnotherProject_ShouldLinkToThatProject', async ({
  mount,
  page,
}) => {
  await mount(<ActionChip action={{ ...retroActionRef, key: 'SHOP-9' }} />, mountOptions);
  await expect(page.getByTestId(itemPeekTestIds.link)).toHaveAttribute(
    'href',
    '/p/SHOP/items/SHOP-9',
  );
});
