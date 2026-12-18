import { expect, test } from '@playwright/experimental-ct-react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { ToastHost } from '../../../components/ToastHost';
import { designSystemOk } from '../ct/designSystemFixture';
import { designTestIds as ids } from '../testIds';
import { CopyTokensButton } from './CopyTokensButton';
import { DesignTokens } from './DesignTokens';
import { LogoPanel } from './LogoPanel';
import { tokensSystem } from './tokensFixture';

const project = { id: 'p1', key: 'SHIP', name: 'ShipLean' } as ProjectDto;

test('DesignTokens_WhenMounted_ShouldDrawEveryRoleRow', async ({ mount, page }) => {
  await mount(<DesignTokens project={project} design={tokensSystem} />);

  const rows = page.getByTestId(ids.roleRow);
  await expect(rows).toHaveCount(7);
  await expect(rows.nth(0)).toContainText('background');
  await expect(rows.nth(0)).toContainText('ground');
  await expect(rows.nth(0)).toContainText('#f6f8fb');
  await expect(rows.nth(0).getByTestId(ids.swatchDark)).toContainText('#10141a');
  await expect(rows.nth(0).getByTestId(ids.contrast)).toHaveText('–');
  await expect(rows.nth(3)).toContainText('Aa');
  await expect(rows.nth(3).getByTestId(ids.contrast)).toContainText('5.4 · 6.2');
  await expect(rows.nth(3).getByTestId(ids.contrast)).toContainText('✓');
});

test('DesignTokens_WhenContrastFails_ShouldShowCrossAndNeeds', async ({ mount, page }) => {
  await mount(<DesignTokens project={project} design={tokensSystem} />);

  const contrast = page.getByTestId(ids.roleRow).nth(4).getByTestId(ids.contrast);
  await expect(contrast).toContainText('✕');
  await expect(contrast).toContainText('2.1 · 1.8');
  await expect(contrast).toContainText('Needs 4.5:1');
});

test('DesignTokens_WhenValueMissingOrNotHex_ShouldSayMissingAndShowText', async ({
  mount,
  page,
}) => {
  await mount(<DesignTokens project={project} design={tokensSystem} />);

  const ring = page.getByTestId(ids.roleRow).nth(5);
  await expect(ring.getByTestId(ids.swatchLight)).toContainText('missing');
  const snapshot = await ring.getByTestId(ids.swatchLight).ariaSnapshot();
  expect(snapshot.match(/missing/g)).toHaveLength(1);
  await expect(ring.getByTestId(ids.swatchDark)).toContainText('oklch(62% 0.2 250 / 0.5)');
});

test('DesignTokens_WhenRoleOptional_ShouldShowTheChipOnlyThere', async ({ mount, page }) => {
  await mount(<DesignTokens project={project} design={tokensSystem} />);

  await expect(page.getByText('optional', { exact: true })).toHaveCount(1);
  await expect(page.getByTestId(ids.roleRow).nth(6)).toContainText('optional');
});

test('DesignTokens_WhenLogos_ShouldDrawLockupsAndNameTheMissingFile', async ({ mount, page }) => {
  await mount(<DesignTokens project={project} design={tokensSystem} />);

  const tiles = page.getByTestId(ids.logoTile);
  await expect(tiles).toHaveCount(6);
  await expect(page.getByTestId(ids.logo)).toContainText('SVG, 6 files');
  await expect(tiles.nth(0).locator('img')).toHaveAttribute('src', /^data:image\/svg\+xml/);
  await expect(tiles.nth(0)).toHaveCSS('background-color', 'rgb(246, 248, 251)');
  await expect(tiles.nth(1)).toHaveCSS('background-color', 'rgb(16, 20, 26)');
  await expect(tiles.nth(4)).toContainText('design/logo/mono.svg is missing or too large to show');
  await expect(tiles.nth(4)).not.toHaveAttribute('style', /background/);
});

test('DesignTokens_WhenLockupNotListed_ShouldSayNoLockup', async ({ mount, page }) => {
  const system = tokensSystem.system!;
  await mount(
    <DesignTokens
      project={project}
      design={{
        ...designSystemOk,
        system: { ...system, logos: system.logos.filter((l) => l.key !== 'lockup-dark') },
      }}
    />,
  );

  const tile = page.getByTestId(ids.logoTile).nth(1);
  await expect(tile).toContainText('No lockup on dark listed');
  await expect(tile).not.toHaveAttribute('style', /background/);
});

test('DesignTokens_WhenType_ShouldListLargestFirstAtRealSizeCappedAt64', async ({
  mount,
  page,
}) => {
  await mount(<DesignTokens project={project} design={tokensSystem} />);

  const rows = page.getByTestId(ids.typeRow);
  await expect(rows).toHaveCount(3);
  await expect(rows.nth(0)).toContainText('90 px');
  await expect(rows.nth(0)).toContainText('--text-display');
  await expect(rows.nth(0)).toContainText('The quick brown fox');
  await expect(rows.nth(0).locator('span').first()).toHaveCSS('font-size', '64px');
  await expect(rows.nth(1).locator('span').first()).toHaveCSS('font-size', '15px');
  await expect(rows.nth(2)).toContainText('13 px');
  await expect(page.getByText('Shown in Inter if it’s installed here.')).toBeVisible();
});

test('DesignTokens_WhenScales_ShouldCapTheSpaceBarButKeepTheNumber', async ({ mount, page }) => {
  await mount(<DesignTokens project={project} design={tokensSystem} />);

  const huge = page.getByTestId(ids.spaceRow).nth(1);
  await expect(huge).toContainText('120 px');
  const bar = (await huge.locator('span').first().boundingBox())!;
  expect(bar.width).toBeLessThanOrEqual(192);
  await expect(page.getByTestId(ids.radiusRow)).toContainText('12 px');
});

test('DesignTokens_WhenNoShadow_ShouldSayShadowNone', async ({ mount, page }) => {
  await mount(<DesignTokens project={project} design={tokensSystem} />);

  await expect(page.getByText('Shadow: none')).toBeVisible();
  await expect(page.getByTestId(ids.shadowRow)).toHaveCount(0);
});

test('DesignTokens_WhenShadowGiven_ShouldDrawATile', async ({ mount, page }) => {
  await mount(<DesignTokens project={project} design={designSystemOk} />);

  await expect(page.getByTestId(ids.shadowRow)).toHaveCount(1);
  await expect(page.getByText('Shadow: none')).toHaveCount(0);
});

test('CopyTokensButton_WhenClicked_ShouldCopyTokensCssAndSayCopied', async ({
  mount,
  page,
  context,
}) => {
  await context.grantPermissions(['clipboard-read', 'clipboard-write']);
  await mount(
    <>
      <CopyTokensButton tokensCss={designSystemOk.system!.tokensCss} />
      <ToastHost />
    </>,
  );

  await page.getByTestId(ids.copyTokens).click();
  await expect(page.getByText('Copied tokens.css')).toBeVisible();
  expect(await page.evaluate(() => navigator.clipboard.readText())).toBe(
    designSystemOk.system!.tokensCss,
  );
});

test('DesignTokens_WhenALogoIsMissing_ShouldKeepItsNoteInsideItsTile', async ({ mount, page }) => {
  const system = tokensSystem.system!;
  await mount(
    <div style={{ width: 400 }}>
      <LogoPanel logos={system.logos} roles={system.roles} />
    </div>,
  );

  const tile = page.getByTestId(ids.logoTile).nth(4);
  await expect(tile).toContainText('is missing or too large to show');
  const tileBox = await tile.boundingBox();
  const noteBox = await tile.locator('span').boundingBox();
  if (!tileBox || !noteBox) throw new Error('the tile and its note should render');
  expect(noteBox.y).toBeGreaterThanOrEqual(tileBox.y);
  expect(noteBox.y + noteBox.height).toBeLessThanOrEqual(tileBox.y + tileBox.height);
});
