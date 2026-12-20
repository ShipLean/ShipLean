import { expect, test } from '@playwright/experimental-ct-react';
import { componentTestIds } from '../../../../components/testIds';
import { demosTestIds as ids } from '../../../demos/testIds';
import { AssetsPanel } from './AssetsPanel';
import { adminProject, assets } from './ct/assetsData';
import { stubAssetFiles } from './ct/assetFiles';

const [bed, cinematic] = assets.assets;
const clip = assets.assets[7];
const CANT_PLAY = "Can't play this file here. Download it instead.";

const panel = () => <AssetsPanel project={adminProject} assets={assets} readOnly={false} />;

test('Play_WhenPressed_ShouldPlayWithTheLengthFromTheFileAndPauseAgain', async ({
  mount,
  page,
}) => {
  await stubAssetFiles(page);
  await mount(panel());
  const row = page.getByTestId(ids.demoAssetRow).nth(0);
  const play = row.getByTestId(ids.demoAssetPlay);

  await expect(play).toHaveText('0:03');
  await expect(play).toHaveAccessibleName(`Play ${bed.name}`);
  await expect(row.getByTestId(ids.demoAssetSeek)).toHaveCount(0);

  await play.click();
  const seek = row.getByTestId(ids.demoAssetSeek);
  await expect(play).toHaveAccessibleName(`Pause ${bed.name}`);
  await expect(seek).toBeVisible();
  await expect(seek).toHaveAccessibleName(`Position in ${bed.name}`);
  await expect(row).toContainText('0:03');
  await expect.poll(async () => Number(await seek.inputValue())).toBeGreaterThan(0);

  await play.click();
  await expect(play).toHaveAccessibleName(`Play ${bed.name}`);
  const stopped = await seek.inputValue();
  await expect(seek).toHaveValue(stopped);
  await expect(seek).toBeVisible();
});

test('Seek_WithTheKeyboard_ShouldMoveThePosition', async ({ mount, page }) => {
  await stubAssetFiles(page);
  await mount(panel());
  const row = page.getByTestId(ids.demoAssetRow).nth(0);
  const play = row.getByTestId(ids.demoAssetPlay);
  await play.click();
  await expect(play).toHaveAccessibleName(`Pause ${bed.name}`);
  await play.click();
  const seek = row.getByTestId(ids.demoAssetSeek);

  await seek.focus();
  await seek.press('End');
  await expect(seek).toHaveValue('3');
  await seek.press('ArrowLeft');
  await expect(seek).toHaveValue('2');
  await seek.press('Home');
  await expect(seek).toHaveValue('0');
  await seek.press('ArrowRight');
  await expect(seek).toHaveValue('1');
});

test('Play_WhenAnotherAssetStarts_ShouldStopTheFirst', async ({ mount, page }) => {
  await stubAssetFiles(page, { seconds: 10 });
  await mount(panel());
  const first = page.getByTestId(ids.demoAssetRow).nth(0);
  const second = page.getByTestId(ids.demoAssetRow).nth(1);

  await first.getByTestId(ids.demoAssetPlay).click();
  await expect(first.getByTestId(ids.demoAssetPlay)).toHaveAccessibleName(`Pause ${bed.name}`);
  await second.getByTestId(ids.demoAssetPlay).click();

  await expect(second.getByTestId(ids.demoAssetPlay)).toHaveAccessibleName(
    `Pause ${cinematic.name}`,
  );
  await expect(first.getByTestId(ids.demoAssetPlay)).toHaveAccessibleName(`Play ${bed.name}`);
});

test('Play_WhenTheTrackEnds_ShouldGoBackToPlayAndHideTheBar', async ({ mount, page }) => {
  await stubAssetFiles(page);
  await mount(panel());
  const row = page.getByTestId(ids.demoAssetRow).nth(0);
  const play = row.getByTestId(ids.demoAssetPlay);
  await play.click();
  await expect(play).toHaveAccessibleName(`Pause ${bed.name}`);
  await play.click();
  const seek = row.getByTestId(ids.demoAssetSeek);
  await seek.focus();
  await seek.press('End');
  await seek.press('ArrowLeft');
  await expect(seek).toHaveValue('2');

  await play.click();

  await expect(play).toHaveAccessibleName(`Play ${bed.name}`);
  await expect(seek).toHaveCount(0);
  await expect(play).toHaveText('0:03');
});

test('Play_WhenTheFileCannotBePlayed_ShouldSayToDownloadItInstead', async ({ mount, page }) => {
  await stubAssetFiles(page, { brokenIds: [bed.id] });
  await mount(panel());
  const row = page.getByTestId(ids.demoAssetRow).nth(0);

  await expect(row.getByTestId(ids.demoAssetPlayError)).toHaveText(CANT_PLAY);
  await expect(row.getByTestId(ids.demoAssetDownload)).toBeVisible();
  await expect(page.getByTestId(ids.demoAssetPlayError)).toHaveCount(1);
});

test('Play_WhenTheFileIsHealthy_ShouldShowNoError', async ({ mount, page }) => {
  await stubAssetFiles(page);
  await mount(panel());

  await expect(page.getByTestId(ids.demoAssetRow).nth(0).getByTestId(ids.demoAssetPlay)).toHaveText(
    '0:03',
  );
  await expect(page.getByTestId(ids.demoAssetPlayError)).toHaveCount(0);
});

test('Play_WhenThePanelGoesAway_ShouldStopTheSound', async ({ mount, page }) => {
  await stubAssetFiles(page, { seconds: 10 });
  const component = await mount(panel());
  const play = page.getByTestId(ids.demoAssetRow).nth(0).getByTestId(ids.demoAssetPlay);
  await play.click();
  await expect(play).toHaveAccessibleName(`Pause ${bed.name}`);
  // The audio element is not reachable by a test id: keep a handle on it to see it stop after the panel is gone.
  const audio = await page.evaluateHandle(() => document.querySelector('audio'));
  expect(await audio.evaluate((el) => el?.paused)).toBe(false);

  await component.unmount();

  expect(await audio.evaluate((el) => el?.paused)).toBe(true);
});

test('Clip_WhenPlayIsPressed_ShouldOpenItInADialogAndStopItWhenClosed', async ({ mount, page }) => {
  await stubAssetFiles(page, { seconds: 10 });
  await mount(panel());
  const row = page.getByTestId(ids.demoAssetRow).last();
  await expect(row.getByTestId(ids.demoAssetPlay)).toHaveText('0:10');
  await expect(page.getByTestId(ids.demoAssetVideoDialog)).toHaveCount(0);

  await row.getByTestId(ids.demoAssetPlay).click();

  const dialog = page.getByTestId(ids.demoAssetVideoDialog);
  await expect(dialog).toContainText(clip.name);
  const video = dialog.getByTestId(ids.demoAssetVideo);
  await expect(video).toHaveAttribute('src', clip.contentUrl);
  await expect(video).toHaveJSProperty('controls', true);
  await expect.poll(() => video.evaluate((el: HTMLVideoElement) => !el.paused)).toBe(true);
  const handle = await video.elementHandle();

  await dialog.getByTestId(componentTestIds.dialogClose).click();

  await expect(dialog).toHaveCount(0);
  expect(await handle!.evaluate((el: HTMLVideoElement) => el.paused)).toBe(true);
});

test('Clip_WhenItOpensWhileMusicPlays_ShouldStopTheMusic', async ({ mount, page }) => {
  await stubAssetFiles(page, { seconds: 10 });
  await mount(panel());
  const music = page.getByTestId(ids.demoAssetRow).nth(0).getByTestId(ids.demoAssetPlay);
  await music.click();
  await expect(music).toHaveAccessibleName(`Pause ${bed.name}`);

  await page.getByTestId(ids.demoAssetRow).last().getByTestId(ids.demoAssetPlay).click();

  await expect(page.getByTestId(ids.demoAssetVideoDialog)).toBeVisible();
  await expect(music).toHaveAccessibleName(`Play ${bed.name}`);
});
