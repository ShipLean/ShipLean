import { expect, test } from '@playwright/experimental-ct-react';
import { priya } from '../../workItem/ct/fixtures';
import { stubApi } from '../../workItem/ct/stubApi';
import { stubComments } from '../../workItem/ct/stubDetails';
import { stubSide } from '../../workItem/ct/stubSide';
import { WorkItemFormHarness } from '../../workItem/ct/WorkItemFormHarness';
import { designReviewTestIds as dr } from '../../designReview/testIds';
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

async function stubAll(page: StubbedPage, reviewOn: boolean) {
  const body = mockups(3, 1);
  body.pages.push({
    id: 'd1',
    name: 'setup-choices.html',
    sizeBytes: 96000,
    design: true,
    openComments: 3,
  });
  await stubApi(page, feature);
  await stubSide(page, priya, [], []);
  await stubComments(page, priya, []);
  await stubFeature(page);
  await stubDesignOn(page, true, reviewOn);
  await stubMockups(page, body);
}

test('Strip_WhenDesignReviewOn_ShouldListTheDesignWithItsOpenComments', async ({ mount, page }) => {
  await stubAll(page, true);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await expect(screen.getByTestId(dr.featureDesignEntry)).toContainText('setup-choices.html');
  await expect(screen.getByTestId(dr.featureDesignComments)).toHaveText('3 open comments');
  await expect(screen.getByTestId(ids.mockupStripCount)).toHaveText('3 screens and 1 page');
  await expect(screen.getByTestId(dr.featureDesignEntry).getByRole('link')).toHaveAttribute(
    'href',
    '/p/SHIP/design/mockups/SHIP-100?file=setup-choices.html',
  );
  await page.screenshot({ path: '/tmp/s2551-SHIP-2568/shots/feature.desktop.png' });
});

test('Strip_WhenDesignReviewOff_ShouldShowNoDesigns', async ({ mount, page }) => {
  await stubAll(page, false);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await expect(screen.getByTestId(ids.mockupStrip)).toBeVisible();
  await expect(screen.getByTestId(dr.featureDesignStrip)).toHaveCount(0);
  await expect(screen.getByTestId(dr.featureDesignComments)).toHaveCount(0);
  await expect(screen.getByText('Designs to review')).toHaveCount(0);
});
