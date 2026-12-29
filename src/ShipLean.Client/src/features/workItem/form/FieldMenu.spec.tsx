import { expect, test } from '@playwright/experimental-ct-react';
import { FieldMenuHarness } from '../ct/FieldMenuHarness';
import { workItemTestIds as ids } from '../testIds';

const harness = 'field-menu-harness';

test('FieldMenu_WhenCellLook_ShouldHaveNoBorderUntilOpened', async ({ mount, page }) => {
  await mount(<FieldMenuHarness look="cell" />);
  const button = page.getByTestId(harness);
  await expect(button).toHaveCSS('border-top-color', 'rgba(0, 0, 0, 0)');
  await button.click();
  await expect(page.getByTestId(ids.menu)).toBeVisible();
  await expect(button).not.toHaveCSS('border-top-color', 'rgba(0, 0, 0, 0)');
});

test('FieldMenu_WhenIconLookAlignedEnd_ShouldBe22pxAndOpenFromTheRight', async ({
  mount,
  page,
}) => {
  await mount(<FieldMenuHarness look="icon" align="end" />);
  const button = page.getByTestId(harness);
  await expect(button).toHaveCSS('width', '22px');
  await expect(button).toHaveText('⋯');
  await button.click();
  const menu = await page.getByTestId(ids.menu).boundingBox();
  const box = await button.boundingBox();
  expect(Math.round((menu?.x ?? 0) + (menu?.width ?? 0))).toBe(
    Math.round((box?.x ?? 0) + (box?.width ?? 0)),
  );
});

test('FieldMenu_WhenEscPressedInTheMenu_ShouldReturnFocusToItsButton', async ({ mount, page }) => {
  await mount(<FieldMenuHarness look="control" />);
  const button = page.getByTestId(harness);
  await button.click();
  const item = page.getByTestId(ids.menu).locator('button');
  await item.focus();

  await item.press('Escape');

  await expect(page.getByTestId(ids.menu)).toHaveCount(0);
  await expect(button).toBeFocused();
});
