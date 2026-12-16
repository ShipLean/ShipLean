import { expect, test } from '@playwright/experimental-ct-react';
import { attachmentTestIds as ids } from '../testIds';
import { stubVideoPage } from './ct/stubVideoPage';
import { VideoScreenHarness } from './ct/VideoScreenHarness';
import { videoView } from './ct/videoFixtures';

const mountProps = { itemKey: videoView.workItem.key, attachmentId: videoView.attachment.id };
const second = {
  ...videoView.attachment,
  id: 'v2',
  name: 'card-expiry-bug.webm',
  sizeBytes: 3_250_000,
  downloadUrl: '/api/attachments/v2/content',
};

test('VideoScreen_WhenMetadataLoads_ShouldShowHeaderPlayerAndAboutThisVideo', async ({
  mount,
  page,
}) => {
  await stubVideoPage(page, videoView);
  const screen = await mount(<VideoScreenHarness {...mountProps} />);

  await expect(screen.getByTestId(ids.videoBack)).toContainText('SHIP-141 Saved card picker');
  await expect(screen.getByTestId(ids.videoName)).toHaveText('checkout-repro.mp4');
  await expect(screen.getByTestId(ids.videoMeta)).toContainText('1.0 MB · uploaded by');
  await expect(screen.getByTestId(ids.videoDownload)).toHaveAttribute(
    'href',
    '/api/attachments/v1/content',
  );
  await expect(screen.getByTestId(ids.videoDownload)).toHaveAttribute(
    'download',
    'checkout-repro.mp4',
  );
  await expect(screen.getByTestId(ids.videoStage)).toBeVisible();
  await expect(screen.getByTestId(ids.videoKeys)).toBeVisible();
  await expect(screen.getByTestId(ids.videoPlayer)).toBeVisible();
  await expect(screen.getByTestId(ids.videoAbout)).toContainText('MP4');
  await expect(screen.getByTestId(ids.videoLength)).toHaveText(/^0:0[78]$/);
  await expect(screen.getByTestId(ids.videoPicture)).toHaveText(/^\d+ × \d+$/);
  await expect(screen.getByTestId(ids.videoFormats)).toContainText('MP4, WebM and MOV');
});

test('VideoScreen_WhenItemHasOtherVideos_ShouldListThemWithLinksToTheirPages', async ({
  mount,
  page,
}) => {
  await stubVideoPage(page, { ...videoView, otherVideos: [second] });
  const screen = await mount(<VideoScreenHarness {...mountProps} />);
  const rows = screen.getByTestId(ids.videoSibling);

  await expect(screen.getByTestId(ids.videoSiblings)).toContainText('Videos on SHIP-141');
  await expect(rows).toHaveText([/checkout-repro\.mp4/, /card-expiry-bug\.webm/]);
  await expect(rows.first()).toHaveAttribute('aria-current', 'page');
  await expect(rows.first().getByRole('link')).toHaveCount(0);
  await expect(rows.last().getByRole('link')).toHaveAttribute(
    'href',
    '/p/SHIP/items/SHIP-141/attachments/v2',
  );
});

test('VideoScreen_WhenPlayedTwice_ShouldRecordOnePlay', async ({ mount, page }) => {
  const plays: string[] = [];
  await stubVideoPage(page, videoView, { plays });
  const screen = await mount(<VideoScreenHarness {...mountProps} />);
  const video = screen.getByTestId(ids.videoElement);
  await expect(screen.getByTestId(ids.videoLength)).toHaveText(/^0:0[78]$/);

  await video.evaluate(async (element: HTMLVideoElement) => {
    element.muted = true;
    await element.play();
    element.pause();
    await element.play();
  });

  await expect.poll(() => plays).toHaveLength(1);
  expect(plays[0]).toContain('/api/attachments/v1/plays');
});

test('VideoScreen_WhenTheVideoCannotPlay_ShouldShowDashesForLengthAndPicture', async ({
  mount,
  page,
}) => {
  await stubVideoPage(page, videoView, { playable: false });
  const screen = await mount(<VideoScreenHarness {...mountProps} />);

  await expect(screen.getByTestId(ids.videoCannotPlay)).toBeVisible();
  await expect(screen.getByTestId(ids.videoLength)).toHaveText('—');
  await expect(screen.getByTestId(ids.videoPicture)).toHaveText('—');
  await expect(screen.getByTestId(ids.videoAbout)).toContainText('MP4');
});

test('VideoScreen_WhenTheVideoReadIsNotFound_ShouldShowTheUnavailableState', async ({
  mount,
  page,
}) => {
  await stubVideoPage(page, videoView, {
    videoError: { status: 404, code: 'not_found', error: 'Attachment not found.' },
  });
  const screen = await mount(<VideoScreenHarness {...mountProps} />);

  await expect(screen.getByTestId(ids.notFound)).toContainText('Attachment not found.');
  await expect(screen.getByTestId(ids.videoScreen)).toHaveCount(0);
});

test('VideoScreen_WhenTheFileIsNotAVideo_ShouldSayItIsNotAMarkdownFile', async ({
  mount,
  page,
}) => {
  await stubVideoPage(page, videoView, {
    videoError: { status: 400, code: 'not_video', error: 'That attachment is not a video.' },
  });
  const screen = await mount(<VideoScreenHarness {...mountProps} />);

  await expect(screen.getByTestId(ids.loadFailed)).toHaveText(
    /That attachment is not a Markdown file\./,
  );
  await expect(screen.getByTestId(ids.videoScreen)).toHaveCount(0);
});
