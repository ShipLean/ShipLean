import { expect, test } from '@playwright/experimental-ct-react';
import type { AttachmentFrameDto } from '@shiplean/core/api/attachments';
import { designTestIds } from '../../design/testIds';
import { stubFeature } from '../../feature/ct/stubFeature';
import { AttachmentHarness } from '../ct/AttachmentHarness';
import { attachmentTestIds as ids } from '../testIds';

const htmlView: AttachmentFrameDto = {
  attachment: {
    id: 'h1',
    workItemId: 'w1',
    name: 'how-it-could-work.html',
    contentType: 'text/html',
    sizeBytes: 8192,
    uploadedBy: null,
    createdAt: '2026-12-16T08:00:00+00:00',
    createdLabel: '16 Dec',
    downloadUrl: '/api/attachments/h1/content',
    kind: 'file',
    replacedCount: 0,
    agentName: null,
    via: null,
    youtube: null,
    screenMockup: false,
    design: false,
  },
  workItem: {
    id: 'w1',
    key: 'SHIP-151',
    title: 'Remember device',
    type: { id: 'story', name: 'Story' },
  },
  frame: { baseUrl: '/api/mockups/tok1/' },
};

const mountProps = { itemKey: htmlView.workItem.key, attachmentId: htmlView.attachment.id };

const json = (status: number, body: unknown) => ({
  status,
  contentType: 'application/json',
  body: JSON.stringify(body),
});

// The reads an HTML attachment's page makes: Markdown says not_markdown, video says not_video, then the frame read answers
// `frame`; the page itself is served under /api/mockups/.
async function stubHtmlPage(
  page: Parameters<typeof stubFeature>[0],
  frame: { status: number; body: unknown },
) {
  const stub = await stubFeature(page);
  stub.failNext('markdownView', 400, { error: 'Not a Markdown file.', code: 'not_markdown' });
  await page.route('**/api/attachments/*/video', (route) =>
    route.fulfill(json(400, { code: 'not_video', error: 'That attachment is not a video.' })),
  );
  await page.route('**/api/attachments/*/frame', (route) =>
    route.fulfill(json(frame.status, frame.body)),
  );
  await page.route('**/api/mockups/**', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'text/html',
      body: '<!doctype html><h1 data-testid="how-heading">How it could work</h1>',
    }),
  );
}

test('HtmlPage_WhenNotMarkdownNorVideo_ShouldRenderThePageInTheSandbox', async ({
  mount,
  page,
}) => {
  await stubHtmlPage(page, { status: 200, body: htmlView });
  const screen = await mount(<AttachmentHarness {...mountProps} />);

  await expect(screen.getByTestId(ids.htmlScreen)).toBeVisible();
  await expect(screen.getByTestId(ids.htmlName)).toHaveText('how-it-could-work.html');
  const frame = screen.getByTestId(designTestIds.mockupFrame);
  await expect(frame).toHaveAttribute('sandbox', 'allow-scripts');
  await expect(frame).toHaveAttribute('src', '/api/mockups/tok1/how-it-could-work.html');
  await expect(frame.contentFrame().getByTestId('how-heading')).toHaveText('How it could work');
});

test('HtmlPage_WhenShown_ShouldKeepDownloadAndOpenInATab', async ({ mount, page }) => {
  await stubHtmlPage(page, { status: 200, body: htmlView });
  const screen = await mount(<AttachmentHarness {...mountProps} />);

  const download = screen.getByTestId(ids.htmlDownload);
  await expect(download).toHaveAttribute('href', '/api/attachments/h1/content');
  await expect(download).toHaveAttribute('download', 'how-it-could-work.html');
  await expect(screen.getByTestId(ids.htmlOpenTab)).toHaveAttribute(
    'href',
    '/api/mockups/tok1/how-it-could-work.html',
  );
});

test('HtmlPage_WhenADesignAndReviewIsOff_ShouldStayOnThePlainPage', async ({ mount, page }) => {
  await stubHtmlPage(page, {
    status: 200,
    body: { ...htmlView, attachment: { ...htmlView.attachment, design: true } },
  });
  const screen = await mount(<AttachmentHarness {...mountProps} />);

  await expect(screen.getByTestId(designTestIds.mockupFrame)).toBeVisible();
  await expect(screen.getByTestId(ids.htmlDownload)).toBeVisible();
});

test('HtmlPage_WhenTheFrameReadIsNotFound_ShouldShowTheUnavailableState', async ({
  mount,
  page,
}) => {
  await stubHtmlPage(page, {
    status: 404,
    body: { code: 'not_found', error: 'That attachment does not exist.' },
  });
  const screen = await mount(<AttachmentHarness {...mountProps} />);

  await expect(screen.getByTestId(ids.notFound)).toContainText('That attachment does not exist.');
  await expect(screen.getByTestId(ids.htmlScreen)).toHaveCount(0);
});
