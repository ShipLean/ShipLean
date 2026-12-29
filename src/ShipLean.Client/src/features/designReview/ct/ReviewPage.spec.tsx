import { expect, test } from '@playwright/experimental-ct-react';
import type { AttachmentFrameDto } from '@shiplean/core/api/attachments';
import { AppRoutes } from '../../../AppRoutes';
import { attachmentTestIds } from '../../attachment/testIds';
import { designOnShell } from '../../design/ct/designShell';
import { designTestIds } from '../../design/testIds';
import { designReviewTestIds as ids } from '../testIds';
import { ReviewHeaderHarness } from './ReviewHeaderHarness';
import { REVIEW_DESIGN, REVIEW_ITEM, reviewRoute, stubReview } from './stubReview';
import type { ReviewStateName } from './stubReview';

async function open(
  page: Parameters<typeof stubReview>[0],
  mount: (
    c: React.JSX.Element,
    o: { hooksConfig: { fullWindow: true; route: string } },
  ) => Promise<unknown>,
  state: ReviewStateName,
  route = reviewRoute(),
  arrange?: () => Promise<void>,
) {
  const calls = await stubReview(page, state);
  await arrange?.();
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route } });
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

test('ReviewPage_WhenReviewIsTurnedOffUnderIt_ShouldFallBackToThePlainViewer', async ({
  mount,
  page,
}) => {
  await stubReview(page, 'rest');
  // The review read is refused. The projects list says review is on until that refusal, and off for any read after it, so
  // only a refetch the page itself asks for (the invalidation) can turn the viewer back to the plain frame.
  let refused = false;
  await page.route(
    (url) => url.pathname === '/api/projects/p1/design/reviews/SHIP-104',
    (route) => {
      refused = true;
      return route.fulfill({
        status: 403,
        contentType: 'application/json',
        body: JSON.stringify({
          error: 'Design review is turned off for this project.',
          code: 'design_review_disabled',
        }),
      });
    },
  );
  await page.route(
    (url) => url.pathname === '/api/projects',
    (route) => {
      if (!refused) return route.fallback();
      return route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify(
          (designOnShell.projects ?? []).map((p) => ({ ...p, designReviewEnabled: false })),
        ),
      });
    },
  );
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
  await expect(page.getByTestId(designTestIds.mockupFrame)).toBeVisible();
  await expect(page.getByTestId(designTestIds.designOff)).toHaveCount(0);
  await expect(page.getByTestId(ids.page)).toHaveCount(0);
});

// A work item's side panel and shared links open the file's attachment address.
async function stubAttachment(page: Parameters<typeof stubReview>[0], design: boolean) {
  const refuse = (code: string) => ({
    status: 400,
    contentType: 'application/json',
    body: JSON.stringify({ code, error: 'Not that kind of file.' }),
  });
  const view: AttachmentFrameDto = {
    attachment: {
      id: 'att-3',
      workItemId: 'f1',
      name: REVIEW_DESIGN,
      contentType: 'text/html',
      sizeBytes: 1200,
      uploadedBy: null,
      createdAt: '2026-12-19T09:30:00Z',
      createdLabel: '09:30',
      downloadUrl: '/api/attachments/att-3/content',
      kind: 'file',
      replacedCount: 0,
      agentName: null,
      via: null,
      youTube: null,
      screenMockup: false,
      design,
    },
    workItem: {
      id: 'f1',
      key: REVIEW_ITEM,
      title: 'First-run setup',
      type: { id: 'feature', name: 'Feature' },
    },
    frame: { baseUrl: '/api/mockups/tok/' },
  };
  await page.route('**/api/attachments/att-3/markdown', (route) =>
    route.fulfill(refuse('not_markdown')),
  );
  await page.route('**/api/attachments/att-3/video', (route) => route.fulfill(refuse('not_video')));
  await page.route('**/api/attachments/att-3/frame', (route) =>
    route.fulfill({ contentType: 'application/json', body: JSON.stringify(view) }),
  );
}
const attachmentRoute = `/p/SHIP/items/${REVIEW_ITEM}/attachments/att-3`;

test('AttachmentAddress_WhenTheFileIsADesign_ShouldOpenItsReview', async ({ mount, page }) => {
  await open(page, mount, 'rest', attachmentRoute, () => stubAttachment(page, true));
  await expect(page.getByTestId(ids.page)).toBeVisible();
  await expect(page.getByTestId(ids.panel)).toBeVisible();
  await expect(page.getByTestId(ids.frame)).toHaveAttribute(
    'src',
    `/api/design-frames/tok/${REVIEW_DESIGN}`,
  );
});

test('AttachmentAddress_WhenTheFileIsNotADesign_ShouldShowThePlainPage', async ({
  mount,
  page,
}) => {
  await open(page, mount, 'rest', attachmentRoute, () => stubAttachment(page, false));
  await expect(page.getByTestId(attachmentTestIds.htmlScreen)).toBeVisible();
  await expect(page.getByTestId(ids.page)).toHaveCount(0);
});

test('ReviewPage_ShouldOfferTheDesignAsADownload', async ({ mount, page }) => {
  await open(page, mount, 'rest');
  const download = page.getByTestId(designTestIds.mockupDownload);
  await expect(download).toHaveAttribute('href', '/api/attachments/att-3/content');
  await expect(download).toHaveAttribute('download', REVIEW_DESIGN);
});
