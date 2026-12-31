import { expect, test } from '@playwright/experimental-ct-react';
import type { MockupPageDto } from '@shiplean/core/api/design';
import { asksTestIds } from '../../asks/testIds';
import { designReviewTestIds as dr } from '../../designReview/testIds';
import { priya } from '../../workItem/ct/fixtures';
import { stubApi } from '../../workItem/ct/stubApi';
import { stubComments } from '../../workItem/ct/stubDetails';
import { stubSide } from '../../workItem/ct/stubSide';
import { WorkItemFormHarness } from '../../workItem/ct/WorkItemFormHarness';
import { workItemTestIds } from '../../workItem/testIds';
import { stubDesignOn } from '../ct/stubDesign';
import { feature, stubFeature } from '../ct/stubFeature';
import { featureTestIds } from '../testIds';
import { mockups, stubMockups } from './ct/stubMockups';

const route = { hooksConfig: { route: '/p/SHIP/items/SHIP-100' } };

type StubbedPage = Parameters<typeof stubApi>[0] &
  Parameters<typeof stubSide>[0] &
  Parameters<typeof stubComments>[0] &
  Parameters<typeof stubFeature>[0] &
  Parameters<typeof stubDesignOn>[0] &
  Parameters<typeof stubMockups>[0];

const design = (name: string, openComments: number, toAnswer: number): MockupPageDto => ({
  id: name,
  name,
  sizeBytes: 96000,
  design: true,
  openComments,
  screenMockup: false,
  version: null,
  toAnswer,
});

async function stubAll(page: StubbedPage, designs: MockupPageDto[], screens = 0) {
  await stubApi(page, feature);
  await stubSide(page, priya, [], []);
  await stubComments(page, priya, []);
  await stubFeature(page);
  await stubDesignOn(page, true, true);
  await stubMockups(page, { ...mockups(screens, 0), pages: designs });
}

test('Section_WhenAFeatureHasADesign_ShouldSitBetweenDecisionsAndDescription', async ({
  mount,
  page,
}) => {
  await stubAll(page, [design('setup-choices.html', 0, 0)], 2);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  const top = async (testId: string) => (await screen.getByTestId(testId).boundingBox())!.y;
  // Each section is on the page before any position is read.
  await expect(screen.getByTestId(dr.featureDesignStrip)).toBeVisible();
  await expect(screen.getByTestId(featureTestIds.mockupStrip)).toBeVisible();
  await expect(screen.getByTestId(asksTestIds.section)).toBeVisible();
  const tops = [
    await top(asksTestIds.section),
    await top(dr.featureDesignStrip),
    await top(workItemTestIds.description),
    await top(featureTestIds.mockupStrip),
  ];
  expect(tops).toEqual([...tops].sort((a, b) => a - b));
});

test('Section_WhenNothingIsOpen_ShouldStayOpenWithThePurpleEdge', async ({ mount, page }) => {
  await stubAll(page, [design('setup-choices.html', 0, 0)]);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  const section = screen.getByTestId(dr.featureDesignStrip);
  await expect(section).toHaveCSS('border-left-width', '3px');
  // --color-purple in the light theme.
  await expect(section).toHaveCSS('border-left-color', 'rgb(111, 69, 191)');
  await expect(screen.getByTestId(dr.featureDesignFold)).toHaveAttribute('aria-expanded', 'true');
  await expect(screen.getByTestId(dr.featureDesignEntry)).toBeVisible();
  await expect(screen.getByTestId(dr.featureDesignComments)).toHaveText('No open comments');
  await expect(screen.getByTestId(dr.featureDesignToAnswer)).toHaveCount(0);
});

test('Section_WhenFolded_ShouldNameTheDesignsAndOpenAgain', async ({ mount, page }) => {
  await stubAll(page, [design('setup-choices.html', 3, 2), design('settings.html', 0, 0)]);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await expect(screen.getByTestId(dr.featureDesignEntry)).toHaveCount(2);
  await screen.getByTestId(dr.featureDesignFold).click();

  await expect(screen.getByTestId(dr.featureDesignFold)).toHaveAttribute('aria-expanded', 'false');
  await expect(screen.getByTestId(dr.featureDesignEntry)).toHaveCount(0);
  await expect(screen.getByTestId(dr.featureDesignNames)).toHaveText(
    'setup-choices.html, settings.html',
  );
  await expect(screen.getByTestId(dr.featureDesignToAnswer)).toHaveText('2 to answer');

  await screen.getByTestId(dr.featureDesignFold).click();
  await expect(screen.getByTestId(dr.featureDesignEntry)).toHaveCount(2);
});

test('Section_WhenThereAreSeveralDesigns_ShouldTotalThemAndCountEachOne', async ({
  mount,
  page,
}) => {
  await stubAll(page, [design('setup-choices.html', 3, 2), design('settings.html', 1, 1)]);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await expect(screen.getByTestId(dr.featureDesignCount)).toHaveText('2');
  await expect(screen.getByTestId(dr.featureDesignToAnswer)).toHaveText('3 to answer');
  await expect(screen.getByTestId(dr.featureDesignComments)).toHaveText('4 open comments');
  await expect(screen.getByTestId(dr.featureDesignEntryComments)).toHaveText([
    '3 open comments',
    '1 open comment',
  ]);
  await expect(screen.getByTestId(dr.featureDesignEntryToAnswer)).toHaveText([
    '2 to answer',
    '1 to answer',
  ]);
});
