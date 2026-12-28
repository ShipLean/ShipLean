import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import type { DesignMockupFeatureDto, DesignMockupsDto } from '@shiplean/core/api/design';
import fixture from '../../../../../ShipLean.TestSupport/DtoFixtures/design/design-mockups.json' with { type: 'json' };
import { AppRoutes } from '../../../AppRoutes';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { designOnShell } from '../ct/designShell';
import { designTestIds as ids } from '../testIds';

const base = fixture as DesignMockupsDto;
const shipped = base.features[1]!;
const proposed = base.features[0]!;
const png = `data:image/svg+xml,${encodeURIComponent('<svg xmlns="http://www.w3.org/2000/svg" width="40" height="80"><rect width="40" height="80" fill="gray"/></svg>')}`;
const withPictures = (feature: DesignMockupFeatureDto): DesignMockupFeatureDto => ({
  ...feature,
  screens: feature.screens.map((s) => ({
    ...s,
    light: { ...s.light, url: png },
    dark: s.dark ? { ...s.dark, url: png } : null,
  })),
});
const counts = (features: DesignMockupFeatureDto[]) => ({
  all: features.length,
  proposed: features.filter((f) => f.label === 'proposed').length,
  inProgress: features.filter((f) => f.label === 'inProgress').length,
  shipped: features.filter((f) => f.label === 'shipped').length,
  dropped: features.filter((f) => f.label === 'dropped').length,
});

async function open(
  page: Page,
  mount: (c: React.JSX.Element, o: object) => Promise<unknown>,
  features: DesignMockupFeatureDto[],
  query = '',
) {
  await stubShell(page, designOnShell);
  await page.route('**/api/projects/p1/design/mockups', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ features, counts: counts(features) }),
    }),
  );
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: `/p/SHIP/design/mockups${query}` },
  });
}

test('List_ShouldShowOneRowPerFeatureWithLabelKeyTitleAndCounts', async ({ mount, page }) => {
  await open(page, mount, [withPictures(proposed), shipped]);
  await expect(page.getByTestId(ids.listRow)).toHaveCount(2);
  const row = page.getByTestId(ids.listRow).first();
  await expect(row.getByTestId(ids.listRowLabel)).toHaveText('Proposed');
  await expect(row.getByTestId(ids.listRowKey)).toHaveText('SHIP-104');
  await expect(row.getByTestId(ids.listRowTitle)).toHaveText('Dashboard widgets');
  const meta = row.getByTestId(ids.listRowMeta);
  await expect(meta).toContainText('2 screens, 1 page');
  await expect(meta).toContainText('·');
  await expect(meta).toContainText('last added Mon 14 Dec');
  await expect(meta).toHaveCSS('font-size', '11px');
  await expect(meta).toHaveCSS('column-gap', '8px');
});

test('List_WhenFilterShipped_ShouldShowOnlyShippedAndKeepItInTheUrl', async ({ mount, page }) => {
  await open(page, mount, [withPictures(proposed), shipped]);
  await page.getByTestId(ids.listFilterOption).filter({ hasText: 'Shipped' }).click();
  await expect(page.getByTestId(ids.listRow)).toHaveCount(1);
  await expect(page.getByTestId(ids.listRow)).toHaveAttribute('data-key', 'SHIP-105');
  await expect(
    page.getByTestId(ids.listFilterOption).filter({ hasText: 'Shipped' }),
  ).toHaveAttribute('aria-pressed', 'true');
});

test('List_WhenOpenedWithLabelInTheUrl_ShouldShowOnlyThatLabel', async ({ mount, page }) => {
  await open(page, mount, [withPictures(proposed), shipped], '?label=shipped');
  await expect(page.getByTestId(ids.listRow)).toHaveCount(1);
  await expect(page.getByTestId(ids.listRow)).toHaveAttribute('data-label', 'shipped');
});

test('List_WhenALabelHasNoRows_ShouldHideItsFilter', async ({ mount, page }) => {
  await open(page, mount, [withPictures(proposed), shipped]);
  await expect(page.getByTestId(ids.listFilterOption)).toHaveText([
    'All 2',
    'Proposed 1',
    'Shipped 1',
  ]);
});

test('List_WhenMoreScreensThanShown_ShouldShowPlusN', async ({ mount, page }) => {
  await open(page, mount, [{ ...withPictures(proposed), screenCount: 19 }]);
  await expect(page.getByTestId(ids.listRowMore)).toHaveText('+17');
});

test('List_WhenDropped_ShouldFadeTheFilm', async ({ mount, page }) => {
  await open(page, mount, [{ ...withPictures(proposed), label: 'dropped' }]);
  await expect(page.getByTestId(ids.listRowFilm)).toHaveCSS('opacity', '0.55');
});

test('List_WhenShippedOrDropped_ShouldUseTheShorterFilm', async ({ mount, page }) => {
  const features = [
    withPictures(proposed),
    { ...withPictures(proposed), id: 'a', key: 'SHIP-201', label: 'shipped' as const },
    { ...withPictures(proposed), id: 'b', key: 'SHIP-202', label: 'dropped' as const },
  ];
  await open(page, mount, features);
  const films = page.getByTestId(ids.listRowFilm);
  await expect(films.nth(0)).toHaveCSS('height', '132px');
  await expect(films.nth(1)).toHaveCSS('height', '84px');
  await expect(films.nth(2)).toHaveCSS('height', '84px');
});

test('List_WhenLabelInTheUrlHasNoRows_ShouldShowAllWithAllPressed', async ({ mount, page }) => {
  await open(page, mount, [withPictures(proposed), shipped], '?label=dropped');
  await expect(page.getByTestId(ids.listRow)).toHaveCount(2);
  await expect(page.getByTestId(ids.listEmpty)).toHaveCount(0);
  await expect(page.getByTestId(ids.listFilterOption).filter({ hasText: 'All' })).toHaveAttribute(
    'aria-pressed',
    'true',
  );
});

test('List_WhenEmpty_ShouldShowTheEmptyState', async ({ mount, page }) => {
  await open(page, mount, []);
  await expect(page.getByTestId(ids.listEmpty)).toHaveText(
    'No mock-ups yet. Attach a picture or an HTML page to a Feature and mark it as a screen mock-up.',
  );
});

test('List_WhenPhone_ShouldStackRowsAndShowOnlyAll', async ({ mount, page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await open(page, mount, [withPictures(proposed), shipped]);
  await expect(page.getByTestId(ids.listFilterOption).filter({ visible: true })).toHaveText([
    'All 2',
  ]);
  const row = page.getByTestId(ids.listRow).first();
  const meta = await row.getByTestId(ids.listRowMeta).boundingBox();
  const film = await row.getByTestId(ids.listRowFilm).boundingBox();
  expect(film!.y).toBeGreaterThan(meta!.y);
});

test('List_WhenKeyClicked_ShouldOpenTheFeature', async ({ mount, page }) => {
  await open(page, mount, [withPictures(proposed)]);
  await expect(page.getByTestId(ids.listRowKey)).toHaveAttribute('href', '/p/SHIP/items/SHIP-104');
});

test('List_WhenTitleClicked_ShouldOpenTheViewer', async ({ mount, page }) => {
  await open(page, mount, [withPictures(proposed)]);
  await page.getByTestId(ids.listRowTitle).click();
  await expect(page.getByTestId(ids.mockupPage)).toBeVisible();
});
