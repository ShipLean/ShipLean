import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { boardTestIds as ids } from '../testIds';
import { BoardHarness } from './BoardHarness';
import { storiesBoard } from './fixtures';
import { stubBoard } from './stubApi';

// What playwright/index.tsx gives every component spec: the board's real width, and the theme and fullWindow options.
type Page = Parameters<Parameters<typeof test>[2]>[0]['page'];

const route = '/p/SHIP/boards/stories';
const boardWidth = async (page: Page) => (await page.getByTestId(ids.view).boundingBox())!.width;

for (const width of [1280, 1440]) {
  test(`Mount_WhenTheWindowIs${width}Wide_ShouldMakeABoardAsWideAsInTheApp`, async ({
    mount,
    page,
  }) => {
    await page.setViewportSize({ width, height: 800 });
    await stubShell(page);
    await stubBoard(page, storiesBoard());
    const app = await mount(<AppRoutes />, { hooksConfig: { route, fullWindow: true } });
    await expect(page.getByTestId(ids.card).first()).toBeVisible();
    const inTheApp = await boardWidth(page);
    await app.unmount();

    await mount(<BoardHarness />, { hooksConfig: { route } });
    await expect(page.getByTestId(ids.card).first()).toBeVisible();
    expect(await boardWidth(page)).toBe(inTheApp);
  });
}

test('Mount_WhenAtTouchWidth_ShouldFillTheWindow', async ({ mount, page }) => {
  await page.setViewportSize({ width: 900, height: 800 });
  await stubBoard(page, storiesBoard());
  await mount(<BoardHarness />, { hooksConfig: { route } });
  await expect(page.getByTestId(ids.card).first()).toBeVisible();
  expect(await boardWidth(page)).toBe(900);
});

for (const [theme, canvas] of [
  ['light', 'rgb(232, 238, 247)'],
  ['dark', 'rgb(23, 30, 45)'],
] as const) {
  test(`Mount_WhenThemeIs${theme}_ShouldDrawTheBoardInIt`, async ({ mount, page }) => {
    // The opposite of the browser's own scheme, so the option is what decides.
    await page.emulateMedia({ colorScheme: theme === 'dark' ? 'light' : 'dark' });
    await stubBoard(page, storiesBoard());
    await mount(<BoardHarness />, { hooksConfig: { route, theme } });
    await expect(page.getByTestId(ids.card).first()).toBeVisible();
    await expect(page.locator('body')).toHaveCSS('background-color', canvas);
    await expect(page.getByTestId(ids.summary)).toHaveCSS(
      'color',
      theme === 'dark' ? 'rgb(160, 174, 198)' : 'rgb(82, 98, 124)',
    );
  });
}
