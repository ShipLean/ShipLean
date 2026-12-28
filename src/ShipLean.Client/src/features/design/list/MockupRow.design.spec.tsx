import { expect, test } from '@playwright/experimental-ct-react';
import type { DesignMockupFeatureDto, DesignMockupsDto } from '@shiplean/core/api/design';
import fixture from '../../../../../ShipLean.TestSupport/DtoFixtures/design/design-mockups.json' with { type: 'json' };
import { AppRoutes } from '../../../AppRoutes';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { designTestIds } from '../testIds';
import { designReviewTestIds as dr } from '../../designReview/testIds';
import { reviewOnShell } from '../../designReview/ct/stubReview';
import { designOnShell } from '../ct/designShell';

const base = fixture as DesignMockupsDto;
const withDesigns = (count: number): DesignMockupFeatureDto => ({
  ...base.features[0]!,
  designCount: count,
  designs: [
    { id: 'a', name: 'setup-choices.html', openComments: 3, toAnswer: 2 },
    { id: 'b', name: 'home.html', openComments: 0, toAnswer: 0 },
  ].slice(0, count),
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
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/design/mockups' },
  });
}

test('MockupRow_WhenFeatureHasDesigns_ShouldShowTheBadgeAndCount', async ({ mount, page }) => {
  await open(page, mount, true);

  await expect(page.getByTestId(dr.listDesignChip)).toHaveCount(2);
  const first = page.getByTestId(dr.listDesignChip).first();
  await expect(first).toContainText('setup-choices.html');
  await expect(first.getByTestId(dr.listDesignComments)).toHaveText('3 open');
  await expect(first.getByTestId(dr.listDesignToAnswer)).toHaveText('2 to answer');
  await expect(
    page.getByTestId(dr.listDesignChip).last().getByTestId(dr.listDesignComments),
  ).toHaveText('No open comments');
  await expect(first).toHaveAttribute('href', /file=setup-choices\.html/);
});

test('MockupRow_WhenDesignReviewOff_ShouldShowNoBadgeOrCount', async ({ mount, page }) => {
  await open(page, mount, false);

  // The row has loaded before the absence is asserted, so an empty page cannot pass.
  await expect(page.getByTestId(designTestIds.listRow)).toHaveCount(1);
  await expect(page.getByTestId(dr.listDesignBadge)).toHaveCount(0);
  await expect(page.getByTestId(dr.listDesignChip)).toHaveCount(0);
});
