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

async function stubAll(page: StubbedPage, reviewOn: boolean, both = false) {
  const body = mockups(3, 1);
  body.pages.push({
    id: 'd1',
    name: 'setup-choices.html',
    sizeBytes: 96000,
    design: true,
    openComments: 3,
    screenMockup: both,
    version: {
      name: 'setup-choices.html',
      attachmentId: 'd1',
      version: 3,
      versions: 3,
      uploadedLabel: '09:30',
      uploadedBy: 'Claude Code',
    },
    toAnswer: 2,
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
  await expect(screen.getByTestId(dr.featureDesignVersion)).toHaveText('v3 · Claude Code, 09:30');
  await expect(screen.getByTestId(dr.featureDesignToAnswer)).toHaveText('2 to answer');
  await expect(screen.getByTestId(ids.mockupStripCount)).toHaveText('3 screens and 1 page');
  await expect(screen.getByTestId(dr.featureDesignReview)).toHaveAttribute(
    'href',
    '/p/SHIP/design/mockups/SHIP-100?file=setup-choices.html',
  );
});

test('Strip_WhenDesignReviewOff_ShouldShowNoDesigns', async ({ mount, page }) => {
  await stubAll(page, false);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await expect(screen.getByTestId(ids.mockupStrip)).toBeVisible();
  await expect(screen.getByTestId(dr.featureDesignStrip)).toHaveCount(0);
  await expect(screen.getByTestId(dr.featureDesignComments)).toHaveCount(0);
  await expect(screen.getByText('Designs to review')).toHaveCount(0);
});

test('Strip_WhenAPageIsBothAScreenMockupAndADesign_ShouldCountItAsAMockupToo', async ({
  mount,
  page,
}) => {
  await stubAll(page, true, true);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await expect(screen.getByTestId(dr.featureDesignEntry)).toHaveCount(1);
  await expect(screen.getByTestId(ids.mockupStripCount)).toHaveText('3 screens and 2 pages');
});
