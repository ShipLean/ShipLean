import path from 'node:path';
import { expect, test } from '@playwright/experimental-ct-react';
import { stubFeature } from '../../feature/ct/stubFeature';
import { attachmentTestIds as ids } from '../testIds';
import { VideoScreenHarness } from './ct/VideoScreenHarness';
import { videoView } from './ct/videoFixtures';

const mountProps = { itemKey: videoView.workItem.key, attachmentId: videoView.attachment.id };

test('VideoDispatch_WhenNotMarkdown_ShouldOpenTheVideoScreen', async ({ mount, page }) => {
  const stub = await stubFeature(page);
  stub.failNext('markdownView', 400, { error: 'Not a Markdown file.', code: 'not_markdown' });
  await page.route('**/api/attachments/*/video', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify(videoView),
    }),
  );
  await page.route(`**${videoView.attachment.downloadUrl}`, (route) =>
    route.fulfill({
      status: 200,
      contentType: 'video/mp4',
      path: path.resolve(process.cwd(), '../ShipLean.TestSupport/DemoFixtures/demo-fixture.mp4'),
    }),
  );
  const screen = await mount(<VideoScreenHarness {...mountProps} />);

  await expect(screen.getByTestId(ids.videoScreen)).toBeVisible();
  await expect(screen.getByTestId(ids.videoName)).toHaveText(videoView.attachment.name);
  await expect(screen.getByTestId(ids.videoPlayer)).toBeVisible();
});

test('VideoDispatch_WhenMarkdownTooLarge_ShouldStillShowTheUnavailableState', async ({
  mount,
  page,
}) => {
  const stub = await stubFeature(page);
  stub.failNext('markdownView', 400, {
    error: 'This file is too large to show.',
    code: 'markdown_too_large',
  });
  const screen = await mount(<VideoScreenHarness {...mountProps} />);

  await expect(screen.getByTestId(ids.loadFailed)).toContainText('too large');
  await expect(screen.getByTestId(ids.videoScreen)).toHaveCount(0);
});
