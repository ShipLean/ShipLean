import { expect, test } from '@playwright/experimental-ct-react';
import type { DemoAssetDto, DemoAssetsDto } from '@shiplean/core/api/demos';
import { demosTestIds as ids } from '../../../demos/testIds';
import { AssetsPanel } from './AssetsPanel';
import { adminProject, assets, memberProject } from './ct/assetsData';
import { stubAssetFiles } from './ct/assetFiles';

const INTRO =
  "Files this project's videos reuse. Agents choose one by its name, its kind and when to use it.";
const MEMBER_LINE = 'A project admin can add and change them.';
const VOICES_LINE = 'A sprint demo uses one when its note names the presenter.';
const LOGOS_LINE = 'More versions of the logo. Sprint demos use the one under Demo brand.';
const EMPTY_TITLE = 'No assets yet';
const EMPTY =
  'Add the music, voices, logos, images, fonts and clips your videos reuse, and say when to use each one. Agents look here before they make a video.';

const GROUPS = [
  ['Music', 2],
  ['Voices', 1],
  ['Logos', 2],
  ['Images', 1],
  ['Fonts', 1],
  ['Clips', 1],
] as const;

test('Panel_WhenAdmin_ShouldGroupTheAssetsByKindWithTheirLines', async ({ mount, page }) => {
  await stubAssetFiles(page);
  await mount(<AssetsPanel project={adminProject} assets={assets} readOnly={false} />);

  const panel = page.getByTestId(ids.demoAssetsPanel);
  await expect(panel).toContainText('Assets');
  await expect(panel).toContainText(INTRO);
  await expect(panel).not.toContainText(MEMBER_LINE);
  const groups = page.getByTestId(ids.demoAssetGroup);
  await expect(groups).toHaveCount(GROUPS.length);
  for (const [index, [title, count]] of GROUPS.entries()) {
    const group = groups.nth(index);
    await expect(group).toContainText(title);
    await expect(group.getByTestId(ids.demoAssetRow)).toHaveCount(count);
  }
  await expect(groups.nth(1)).toContainText(VOICES_LINE);
  await expect(groups.nth(2)).toContainText(LOGOS_LINE);
  await expect(groups.nth(0)).not.toContainText(VOICES_LINE);
  await expect(page.getByTestId(ids.demoAssetsAdd)).toHaveText('Add asset');
  await expect(page.getByTestId(ids.demoAssetEdit)).toHaveCount(assets.assets.length);
  await expect(page.getByTestId(ids.demoAssetDownload)).toHaveCount(assets.assets.length);
});

test('Row_WhenItHasANoteAndASource_ShouldShowEveryPart', async ({ mount, page }) => {
  await stubAssetFiles(page);
  await mount(<AssetsPanel project={adminProject} assets={assets} readOnly={false} />);

  const bed = page.getByTestId(ids.demoAssetRow).nth(0);
  await expect(bed).toContainText('ShipLean explainer bed');
  await expect(bed).toContainText('ship-it-lean.mp3 · 4.4 MB');
  await expect(bed).toContainText(
    'Drum and bass, energetic. Hit at 1:09, final drop at 3:14. For explainers, not sprint demos.',
  );
  await expect(bed).toContainText('Source: Generated, Pro plan, 11 Dec 2026');
  await expect(bed.getByTestId(ids.demoAssetNoNote)).toHaveCount(0);
  const download = bed.getByTestId(ids.demoAssetDownload);
  await expect(download).toHaveText('Download');
  await expect(download).toHaveAccessibleName(`Download ${assets.assets[0].name}`);
  await expect(download).toHaveAttribute('href', assets.assets[0].contentUrl);
  await expect(download).toHaveAttribute('download', 'ship-it-lean.mp3');
  await expect(bed.getByTestId(ids.demoAssetEdit)).toHaveText('Edit');
  await expect(bed.getByTestId(ids.demoAssetEdit)).toHaveAccessibleName(
    `Edit ${assets.assets[0].name}`,
  );
});

test('Row_WhenItHasNoSource_ShouldSayNoSourceNoted', async ({ mount, page }) => {
  await stubAssetFiles(page);
  await mount(<AssetsPanel project={adminProject} assets={assets} readOnly={false} />);

  await expect(page.getByTestId(ids.demoAssetRow).nth(1)).toContainText('No source noted');
});

test('Row_WhenItHasNoNote_ShouldWarnAndSayWhatAgentsSee', async ({ mount, page }) => {
  await stubAssetFiles(page);
  await mount(<AssetsPanel project={adminProject} assets={assets} readOnly={false} />);

  const clip = page.getByTestId(ids.demoAssetRow).last();
  const warning = clip.getByTestId(ids.demoAssetNoNote);
  await expect(warning).toHaveText('No note on when to use it.');
  await expect(clip).toContainText('Agents see only its name and kind.');
  await expect(clip).toContainText('No source noted');
  expect(await warning.evaluate((el) => getComputedStyle(el).color)).not.toBe(
    await clip.evaluate((el) => getComputedStyle(el).color),
  );
  await expect(page.getByTestId(ids.demoAssetNoNote)).toHaveCount(1);
});

test('Preview_ByKind_ShouldShowAPictureAFontSampleAVoiceLabelOrTheExtension', async ({
  mount,
  page,
}) => {
  await stubAssetFiles(page);
  const other: DemoAssetDto = {
    ...assets.assets[6],
    id: 'other-1',
    name: 'Brand guide',
    kind: 'other',
    fileName: 'guide.pdf',
    contentType: 'application/pdf',
    preview: 'none',
  };
  const withOther: DemoAssetsDto = { ...assets, assets: [...assets.assets, other] };
  await mount(<AssetsPanel project={adminProject} assets={withOther} readOnly={false} />);

  const rows = page.getByTestId(ids.demoAssetRow);
  await expect(rows).toHaveCount(9);
  const preview = (index: number) => rows.nth(index).getByTestId(ids.demoAssetPreview);
  await expect(preview(2)).toHaveText('Voice');
  await expect(preview(6)).toHaveText('Aa');
  await expect(preview(8)).toHaveText('PDF');
  await expect(rows.nth(8).locator('img')).toHaveCount(0);
  for (const index of [3, 4, 5]) {
    const picture = preview(index).locator('img');
    await expect(picture).toHaveAttribute('src', assets.assets[index].contentUrl);
    await expect(picture).toHaveAttribute('alt', '');
    expect(await preview(index).evaluate((el) => getComputedStyle(el).backgroundImage)).toContain(
      'conic-gradient',
    );
  }
  await expect(page.getByTestId(ids.demoAssetGroup).last()).toContainText('Other');
  await expect(page.getByTestId(ids.demoAssetGroup).last()).toContainText('Brand guide');
});

test('Panel_WhenMember_ShouldHideAddAndEditAndExplainWhoCanChangeThem', async ({ mount, page }) => {
  await stubAssetFiles(page);
  await mount(<AssetsPanel project={memberProject} assets={assets} readOnly />);

  const panel = page.getByTestId(ids.demoAssetsPanel);
  await expect(panel).toContainText(INTRO);
  await expect(panel).toContainText(MEMBER_LINE);
  await expect(page.getByTestId(ids.demoAssetDownload)).toHaveCount(assets.assets.length);
  await expect(page.getByTestId(ids.demoAssetsAdd)).toHaveCount(0);
  await expect(page.getByTestId(ids.demoAssetEdit)).toHaveCount(0);
});

test('Panel_WhenEmptyForAnAdmin_ShouldTitleItWithoutACountAndOfferAdd', async ({ mount, page }) => {
  await mount(
    <AssetsPanel project={adminProject} assets={{ ...assets, assets: [] }} readOnly={false} />,
  );

  const empty = page.getByTestId(ids.demoAssetsEmpty);
  await expect(empty).toContainText(EMPTY);
  await expect(empty).toHaveText(new RegExp(`^${EMPTY_TITLE}(?!\\.)`));
  // The header has the title and the button, and no count; the body has the title on its own and the text.
  await expect(page.getByTestId(ids.demoAssetsPanel)).toHaveText(
    `AssetsAdd asset${EMPTY_TITLE}${EMPTY}`,
  );
  await expect(page.getByTestId(ids.demoAssetsAdd)).toBeVisible();
  await expect(page.getByTestId(ids.demoAssetGroup)).toHaveCount(0);
});

test('Panel_WhenEmptyForAMember_ShouldSayTheSameWithoutAddAndWithTheMemberLine', async ({
  mount,
  page,
}) => {
  await mount(<AssetsPanel project={memberProject} assets={{ ...assets, assets: [] }} readOnly />);

  await expect(page.getByTestId(ids.demoAssetsPanel)).toHaveText(
    `Assets${EMPTY_TITLE}${EMPTY}${MEMBER_LINE}`,
  );
  await expect(page.getByTestId(ids.demoAssetsAdd)).toHaveCount(0);
});

test('Panel_WhenAddIsPressed_ShouldOpenTheDialogForANewAsset', async ({ mount, page }) => {
  await stubAssetFiles(page);
  await mount(<AssetsPanel project={adminProject} assets={assets} readOnly={false} />);

  await expect(page.getByTestId(ids.demoAssetDialog)).toHaveCount(0);
  await page.getByTestId(ids.demoAssetsAdd).click();

  await expect(page.getByTestId(ids.demoAssetDialog)).toContainText('Add asset');
  await expect(page.getByTestId(ids.demoAssetName)).toHaveValue('');
});

test('Panel_WhenEditIsPressed_ShouldOpenTheDialogForThatAssetAndCloseAgain', async ({
  mount,
  page,
}) => {
  await stubAssetFiles(page);
  await mount(<AssetsPanel project={adminProject} assets={assets} readOnly={false} />);

  await page.getByTestId(ids.demoAssetRow).nth(3).getByTestId(ids.demoAssetEdit).click();

  const dialog = page.getByTestId(ids.demoAssetDialog);
  await expect(dialog).toContainText('Edit asset');
  await expect(page.getByTestId(ids.demoAssetName)).toHaveValue(assets.assets[3].name);
  await page.keyboard.press('Escape');
  await expect(dialog).toHaveCount(0);
});

// Text with no spaces in it, as people type: a file name, a note and a source. Nothing may push the panel wider.
const longText = {
  ...assets.assets[0],
  fileName: `${'f'.repeat(120)}.mp3`,
  whenToUse: 'N'.repeat(500),
  source: 'S'.repeat(300),
};
for (const width of [1000, 900, 390]) {
  test(`Row_WhenTheTextHasNoSpacesAt${width}_ShouldWrapInsideThePanel`, async ({ mount, page }) => {
    await page.setViewportSize({ width, height: 900 });
    await stubAssetFiles(page);
    const list = { ...assets, assets: [longText, ...assets.assets.slice(1)] };
    await mount(<AssetsPanel project={adminProject} assets={list} readOnly={false} />);
    const row = page.getByTestId(ids.demoAssetRow).nth(0);
    await expect(row).toContainText('N'.repeat(500));
    await expect(row.getByTestId(ids.demoAssetDownload)).toBeVisible();

    const panel = page.getByTestId(ids.demoAssetsPanel);
    const sizes = await panel.evaluate((el) => ({
      scroll: el.scrollWidth,
      client: el.clientWidth,
    }));
    expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
    const [rowBox, panelBox] = [(await row.boundingBox())!, (await panel.boundingBox())!];
    expect(rowBox.x + rowBox.width).toBeLessThanOrEqual(panelBox.x + panelBox.width + 0.5);
  });
}
