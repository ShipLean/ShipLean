import { expect, test } from '@playwright/experimental-ct-react';
import { priya } from '../../workItem/ct/fixtures';
import { stubApi } from '../../workItem/ct/stubApi';
import { stubComments } from '../../workItem/ct/stubDetails';
import { stubSide } from '../../workItem/ct/stubSide';
import { WorkItemFormHarness } from '../../workItem/ct/WorkItemFormHarness';
import { stubDesignOn } from '../ct/stubDesign';
import { feature, stubFeature } from '../ct/stubFeature';
import { featureTestIds as ids } from '../testIds';
import { mockups, stubMockups } from './ct/stubMockups';

const route = { hooksConfig: { route: '/p/SHIP/items/SHIP-100' } };

type StubbedPage = Parameters<typeof stubApi>[0] &
  Parameters<typeof stubSide>[0] &
  Parameters<typeof stubComments>[0] &
  Parameters<typeof stubFeature>[0] &
  Parameters<typeof stubDesignOn>[0] &
  Parameters<typeof stubMockups>[0];

async function stubAll(
  page: StubbedPage,
  designOn: boolean,
  body: ReturnType<typeof mockups> | null,
) {
  await stubApi(page, feature);
  await stubSide(page, priya, [], []);
  await stubComments(page, priya, []);
  await stubFeature(page);
  await stubDesignOn(page, designOn);
  return stubMockups(page, body);
}

test('Strip_WhenFeatureHasScreensAndAPage_ShouldShowCountsAndSevenScreensAndMore', async ({
  mount,
  page,
}) => {
  await stubAll(page, true, mockups(9, 1));
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);
  await expect(screen.getByTestId(ids.mockupStripCount)).toHaveText('9 screens and 1 page');
  // Seven screens, each a light and a dark picture of which one shows; "+2" for the rest.
  await expect(screen.getByTestId(ids.mockupStripScreen).filter({ visible: true })).toHaveCount(7);
  await expect(screen.getByTestId(ids.mockupStripMore)).toHaveText('+2');
  await expect(screen.getByTestId(ids.mockupStripAdd)).toHaveText('+ Add mock-ups');
});

test('Strip_WhenDarkTheme_ShouldShowTheDarkPictures', async ({ mount, page }) => {
  await page.evaluate(() => document.documentElement.setAttribute('data-theme', 'dark'));
  await stubAll(page, true, mockups(2, 0));
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);
  await expect(screen.getByTestId(ids.mockupStripCount)).toHaveText('2 screens');
  const shown = screen.getByTestId(ids.mockupStripScreen).filter({ visible: true });
  await expect(shown).toHaveCount(2);
  await expect(shown.first()).toHaveAttribute('data-theme-picture', 'dark');
});

test('Strip_WhenNoMarkedFiles_ShouldRenderNothing', async ({ mount, page }) => {
  const calls = await stubAll(page, true, mockups(0, 0));
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);
  await expect(screen.getByTestId(ids.links)).toBeVisible();
  await expect.poll(() => calls.reads).toBeGreaterThan(0);
  await expect(screen.getByTestId(ids.mockupStrip)).toHaveCount(0);
});

test('Strip_WhenDesignOff_ShouldNotFetch', async ({ mount, page }) => {
  const calls = await stubAll(page, false, mockups(2, 1));
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);
  await expect(screen.getByTestId(ids.links)).toBeVisible();
  await expect(screen.getByTestId(ids.mockupStrip)).toHaveCount(0);
  expect(calls.reads).toBe(0);
});

test('Strip_WhenAddMockupsPressed_ShouldOpenTheChooserWithTheTick', async ({ mount, page }) => {
  await stubAll(page, true, mockups(1, 1));
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);
  const chooser = page.waitForEvent('filechooser');
  await screen.getByTestId(ids.mockupStripAdd).click();
  await (
    await chooser
  ).setFiles([{ name: 'a.png', mimeType: 'image/png', buffer: Buffer.alloc(5, 'x') }]);
  await expect(page.getByTestId(ids.dropOverlay)).toBeVisible();
});

test('Strip_WhenOpenPressed_ShouldGoToTheViewer', async ({ mount, page }) => {
  await stubAll(page, true, mockups(1, 1));
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);
  await expect(screen.getByTestId(ids.mockupStripOpen)).toHaveAttribute(
    'href',
    '/p/SHIP/design/mockups/SHIP-100',
  );
  await expect(screen.getByTestId(ids.mockupStripMore)).toHaveCount(0);
  await expect(screen.getByTestId(ids.mockupStripScreen).first()).toBeVisible();
  await expect(screen.getByTestId(ids.mockupStripFilm).locator('a').first()).toHaveAttribute(
    'href',
    '/p/SHIP/design/mockups/SHIP-100?view=pictures',
  );
});
