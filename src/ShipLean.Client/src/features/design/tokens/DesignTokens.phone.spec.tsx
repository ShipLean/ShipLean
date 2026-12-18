import { expect, test } from '@playwright/experimental-ct-react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { designTestIds as ids } from '../testIds';
import { CopyTokensButton } from './CopyTokensButton';
import { DesignTokens } from './DesignTokens';
import { tokensSystem } from './tokensFixture';

const project = { id: 'p1', key: 'SHIP', name: 'ShipLean' } as ProjectDto;

test('DesignTokens_WhenOnPhone_ShouldNotScrollSidewaysAndShowTwoSwatchesPerRole', async ({
  mount,
  page,
}) => {
  await mount(<DesignTokens project={project} design={tokensSystem} />);

  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= document.documentElement.clientWidth,
    ),
  ).toBe(true);
  const row = page.getByTestId(ids.roleRow).first();
  await expect(row.getByTestId(ids.swatchLight)).toBeVisible();
  await expect(row.getByTestId(ids.swatchDark)).toBeVisible();
  const hidden = await row
    .locator('code')
    .evaluateAll((els) => els.every((el) => el.getClientRects().length === 0));
  expect(hidden).toBe(true);
});

test('DesignTokens_WhenValueMissingOnPhone_ShouldReadMissingOnce', async ({ mount, page }) => {
  await mount(<DesignTokens project={project} design={tokensSystem} />);

  const swatch = page.getByTestId(ids.roleRow).nth(5).getByTestId(ids.swatchLight);
  const snapshot = await swatch.ariaSnapshot();
  expect(snapshot.match(/missing/g)).toHaveLength(1);
});

test('CopyTokensButton_WhenOnPhone_ShouldBeHidden', async ({ mount, page }) => {
  await mount(<CopyTokensButton tokensCss=":root {}" />);

  await expect(page.getByTestId(ids.copyTokens)).toBeHidden();
});
