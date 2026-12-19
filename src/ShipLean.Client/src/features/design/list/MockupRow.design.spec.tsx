import { expect, test } from '@playwright/experimental-ct-react';
import type { DesignMockupFeatureDto, DesignMockupsDto } from '@shiplean/core/api/design';
import fixture from '../../../../../ShipLean.TestSupport/DtoFixtures/design/design-mockups.json' with { type: 'json' };
import { AppRoutes } from '../../../AppRoutes';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { designReviewTestIds as dr } from '../../designReview/testIds';
import { reviewOnShell } from '../../designReview/ct/stubReview';
import { designOnShell } from '../ct/designShell';

const base = fixture as DesignMockupsDto;
const withDesigns = (count: number): DesignMockupFeatureDto => ({
  ...base.features[0]!,
  designCount: count,
});

async function open(
  page: Parameters<typeof stubShell>[0],
  mount: (c: React.JSX.Element, o: object) => Promise<unknown>,
  reviewOn: boolean,
) {
  await stubShell(page, reviewOn ? reviewOnShell : designOnShell);
  await page.route('**/api/projects/p1/design/mockups', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        features: [withDesigns(2)],
        counts: { all: 1, proposed: 1, inProgress: 0, shipped: 0, dropped: 0 },
      }),
    }),
  );
  await mount(<AppRoutes />, { hooksConfig: { route: '/p/SHIP/design/mockups' } });
}

test('MockupRow_WhenFeatureHasDesigns_ShouldShowTheBadgeAndCount', async ({ mount, page }) => {
  await open(page, mount, true);

  await expect(page.getByTestId(dr.listDesignBadge)).toBeVisible();
  await expect(page.getByTestId(dr.listDesignCount)).toHaveText('2 designs to review');
  await page.screenshot({ path: '/tmp/s2551-SHIP-2568/shots/list.desktop.png' });
});

test('MockupRow_WhenDesignReviewOff_ShouldShowNoBadgeOrCount', async ({ mount, page }) => {
  await open(page, mount, false);

  await expect(page.getByTestId(dr.listDesignBadge)).toHaveCount(0);
  await expect(page.getByTestId(dr.listDesignCount)).toHaveCount(0);
});
