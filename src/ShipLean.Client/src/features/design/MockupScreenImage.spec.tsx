import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import type { MockupScreenDto } from '@shiplean/core/api/design';
import { MockupScreenImage } from './MockupScreenImage';

const png = (colour: string) =>
  `data:image/svg+xml,${encodeURIComponent(`<svg xmlns="http://www.w3.org/2000/svg" width="4" height="4"><rect width="4" height="4" fill="${colour}"/></svg>`)}`;
const picture = (id: string, colour: string) => ({ id, name: `${id}.png`, url: png(colour) });
const pair: MockupScreenDto = {
  name: 'dashboard-light.png',
  light: picture('light', 'white'),
  dark: picture('dark', 'black'),
};
const lightOnly: MockupScreenDto = { ...pair, dark: null };

const shown = (page: Page) => page.getByTestId('shot').filter({ visible: true });

test('MockupScreenImage_WhenDarkThemeForced_ShouldShowTheDarkPicture', async ({ mount, page }) => {
  await page.evaluate(() => document.documentElement.setAttribute('data-theme', 'dark'));
  await mount(<MockupScreenImage screen={pair} testId="shot" className="size-8" />);
  await expect(shown(page)).toHaveCount(1);
  await expect(shown(page)).toHaveAttribute('src', pair.dark!.url);
  await expect(shown(page)).toHaveAttribute('alt', 'dashboard-light.png');
});

test('MockupScreenImage_WhenLightThemeForced_ShouldShowTheLightPicture', async ({
  mount,
  page,
}) => {
  await page.emulateMedia({ colorScheme: 'dark' });
  await page.evaluate(() => document.documentElement.setAttribute('data-theme', 'light'));
  await mount(<MockupScreenImage screen={pair} testId="shot" className="size-8" />);
  await expect(shown(page)).toHaveCount(1);
  await expect(shown(page)).toHaveAttribute('src', pair.light.url);
});

test('MockupScreenImage_WhenNoDarkPicture_ShouldShowTheLightOneInBothThemes', async ({
  mount,
  page,
}) => {
  await page.evaluate(() => document.documentElement.setAttribute('data-theme', 'dark'));
  await mount(<MockupScreenImage screen={lightOnly} testId="shot" className="size-8" />);
  await expect(shown(page)).toHaveAttribute('src', lightOnly.light.url);
  await page.evaluate(() => document.documentElement.setAttribute('data-theme', 'light'));
  await expect(shown(page)).toHaveAttribute('src', lightOnly.light.url);
});

test('MockupScreenImage_WhenOnlyTheOsIsDark_ShouldShowTheDarkPicture', async ({ mount, page }) => {
  await page.emulateMedia({ colorScheme: 'dark' });
  await mount(<MockupScreenImage screen={pair} testId="shot" className="size-8" />);
  await expect(shown(page)).toHaveAttribute('src', pair.dark!.url);
});
