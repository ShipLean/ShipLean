import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { designReviewTestIds as ids } from '../testIds';
import { ReviewHeaderHarness } from './ReviewHeaderHarness';
import { reviewRoute, stubReview } from './stubReview';
import type { ReviewStateName } from './stubReview';

async function open(
  page: Parameters<typeof stubReview>[0],
  mount: (c: React.JSX.Element, o: { hooksConfig: { route: string } }) => Promise<unknown>,
  state: ReviewStateName,
  route = reviewRoute(),
) {
  const calls = await stubReview(page, state);
  await mount(<AppRoutes />, { hooksConfig: { route } });
  return calls;
}

test('ReviewPage_WhenADesignIsOpen_ShouldShowTheFrameAndThreeTabs', async ({ mount, page }) => {
  await open(page, mount, 'rest');
  await expect(page.getByTestId(ids.page)).toBeVisible();
  await expect(page.getByTestId(ids.frame)).toHaveAttribute('sandbox', 'allow-scripts allow-forms');
  await expect(page.getByTestId(ids.frame)).toHaveAttribute(
    'src',
    '/api/design-frames/tok/setup-choices.html',
  );
  await expect(page.getByTestId(ids.tabAnswers)).toContainText('Answers');
  await expect(page.getByTestId(ids.tabAnswersCount)).toHaveText('3');
  await expect(page.getByTestId(ids.tabComments)).toContainText('Comments');
  await expect(page.getByTestId(ids.tabCommentsCount)).toHaveText('2');
  await expect(page.getByTestId(ids.tabAgent)).toContainText('Agent');
  await expect(page.getByTestId(ids.bodyAnswers)).toBeAttached();
  await page.getByTestId(ids.tabComments).click();
  await expect(page.getByTestId(ids.bodyComments)).toBeAttached();
  await expect(page.getByTestId(ids.bodyAnswers)).toHaveCount(0);
  await page.getByTestId(ids.tabAgent).click();
  await expect(page.getByTestId(ids.bodyAgent)).toBeAttached();
});

test('ReviewPage_WhenNoAgent_ShouldShowNoAgentTab', async ({ mount, page }) => {
  await open(page, mount, 'none');
  await expect(page.getByTestId(ids.tabAnswers)).toBeVisible();
  await expect(page.getByTestId(ids.tabComments)).toBeVisible();
  await expect(page.getByTestId(ids.tabAgent)).toHaveCount(0);
});

test('ReviewPage_WhenTheFileIsNotADesign_ShouldShowThePlainViewer', async ({ mount, page }) => {
  await open(page, mount, 'rest', reviewRoute('plain.html'));
  await expect(page.getByTestId('design-mockup-frame')).toBeVisible();
  await expect(page.getByTestId(ids.page)).toHaveCount(0);
});

test('ReviewPage_WhenTheWorkingStateAgentRuns_ShouldShowADotOnTheAgentTab', async ({
  mount,
  page,
}) => {
  await open(page, mount, 'working');
  await expect(page.getByTestId(ids.tabAgentDot)).toBeVisible();
});

test('ReviewPage_WhenACommentIsInTheLink_ShouldPinItSelected', async ({ mount, page }) => {
  await open(page, mount, 'rest', reviewRoute(undefined, '&comment=c1'));
  await expect(page.getByTestId(ids.frame).contentFrame().locator('#log')).toContainText(
    /"type":"pins".*"on":true\}/,
  );
});

test('ReviewHeader_ShouldShowTheVersion', async ({ mount, page }) => {
  await open(page, mount, 'rest');
  await expect(page.getByTestId(ids.version)).toHaveText('v3 · 09:30');
});

test('ReviewHeader_WhenToggled_ShouldTellTheFrameTheMode', async ({ mount, page }) => {
  await open(page, mount, 'rest');
  const log = page.getByTestId(ids.frame).contentFrame().locator('#log');
  await expect(log).toContainText('"type":"mode","on":true');
  await page.getByTestId(ids.modeToggle).click();
  await expect(log).toContainText('"type":"mode","on":false');
  await expect(page.getByTestId(ids.modeToggle)).toHaveAttribute('aria-pressed', 'false');
});

test('ReviewHeader_WhenANewerVersionWaits_ShouldKeepTheShownVersionsLabel', async ({ mount }) => {
  const component = await mount(<ReviewHeaderHarness />);
  await expect(component.getByTestId(ids.version)).toHaveText('v3 · 09:30');
  // The read moves to v4; the frame still shows v3 until the gate swaps it, so the header keeps v3 and its time.
  await component.getByTestId('read-v4').click();
  await expect(component.getByTestId(ids.version)).toHaveText('v3 · 09:30');
});
