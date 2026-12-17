import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import type { MockupScreenDto } from '@shiplean/core/api/design';
import { ImageViewerHost } from '../../../touch/imageViewer';
import { MockupPictures } from './MockupPictures';

const svg = (colour: string, width = 320, height = 200) =>
  `data:image/svg+xml,${encodeURIComponent(`<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="${height}"><rect width="${width}" height="${height}" fill="${colour}"/></svg>`)}`;
const picture = (id: string, name: string, colour: string) => ({ id, name, url: svg(colour) });
const screens: MockupScreenDto[] = [
  { name: 'dashboard.png', light: picture('a', 'dashboard.png', '#e8eefc'), dark: null },
  {
    name: 'item-light.png',
    light: picture('b', 'item-light.png', '#ffffff'),
    dark: picture('c', 'item-dark.png', '#111111'),
  },
  { name: 'settings.png', light: picture('d', 'settings.png', '#fce8e8'), dark: null },
];

const mountIt = (mount: (c: React.JSX.Element) => Promise<unknown>, list = screens) =>
  mount(
    <>
      <MockupPictures screens={list} featureKey="SHIP-104" />
      <ImageViewerHost />
    </>,
  );
const tiles = (page: Page) => page.getByTestId('design-picture');
const shownImage = (tile: ReturnType<Page['getByTestId']>) =>
  tile.locator('img').filter({ visible: true });

test('Pictures_ShouldShowOneTilePerScreenWithItsName', async ({ mount, page }) => {
  await mountIt(mount);
  await expect(tiles(page)).toHaveCount(3);
  await expect(page.getByTestId('design-picture-name')).toHaveText([
    'dashboard.png',
    'item-light.png',
    'settings.png',
  ]);
});

test('Pictures_WhenDarkTheme_ShouldShowTheDarkPicture', async ({ mount, page }) => {
  await page.evaluate(() => document.documentElement.setAttribute('data-theme', 'dark'));
  await mountIt(mount);
  await expect(shownImage(tiles(page).nth(1))).toHaveAttribute('src', screens[1]!.dark!.url);
  await page.getByTestId('design-picture-open').nth(1).click();
  await expect(page.getByTestId('touch-image-viewer-image')).toHaveAttribute(
    'src',
    screens[1]!.dark!.url,
  );
});

test('Pictures_WhenAPair_ShouldSayLightAndDark', async ({ mount, page }) => {
  await mountIt(mount);
  await expect(tiles(page).nth(1)).toContainText('light and dark');
  await expect(tiles(page).nth(0)).not.toContainText('light and dark');
});

test('Pictures_WhenPressed_ShouldOpenTheImageViewer', async ({ mount, page }) => {
  await mountIt(mount);
  await page.getByTestId('design-picture-open').nth(1).click();
  await expect(page.getByTestId('touch-image-viewer')).toBeVisible();
  await expect(page.getByTestId('touch-image-viewer-image')).toHaveAttribute(
    'src',
    screens[1]!.light.url,
  );
  await page.getByTestId('attachment-viewer-next').click();
  await expect(page.getByTestId('touch-image-viewer-image')).toHaveAttribute(
    'src',
    screens[2]!.light.url,
  );
});

test('Pictures_WhenPhone_ShouldUseTwoColumns', async ({ mount, page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await mountIt(mount);
  const a = await tiles(page).nth(0).boundingBox();
  const b = await tiles(page).nth(1).boundingBox();
  const c = await tiles(page).nth(2).boundingBox();
  expect(Math.abs(a!.y - b!.y)).toBeLessThan(2);
  expect(c!.y).toBeGreaterThan(a!.y);
  expect(b!.x).toBeGreaterThan(a!.x);
});

test('Pictures_WhenLongName_ShouldTruncateWithTitle', async ({ mount, page }) => {
  const name = `${'a-very-long-screen-name-'.repeat(6)}.png`;
  await mountIt(mount, [{ name, light: picture('z', name, '#eee'), dark: null }]);
  const label = page.getByTestId('design-picture-name');
  await expect(label).toHaveAttribute('title', name);
  const clipped = await label.evaluate((el) => el.scrollWidth > el.clientWidth);
  expect(clipped).toBe(true);
});

test('Pictures_WhenNoScreens_ShouldRenderNothing', async ({ mount, page }) => {
  await mountIt(mount, []);
  await expect(page.getByTestId('design-pictures')).toHaveCount(0);
});
