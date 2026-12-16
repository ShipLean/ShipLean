import { expect, test } from '@playwright/experimental-ct-react';
import { attachmentTestIds as ids } from '../testIds';
import { VideoPlayerHarness } from './ct/VideoPlayerHarness';

test('VideoPlayer_WhenFixturePlays_ShouldReportMetadataAndTheFirstPlayOnce', async ({ mount }) => {
  const screen = await mount(<VideoPlayerHarness />);
  const harness = screen.getByTestId('video-player-harness');
  const video = screen.getByTestId(ids.videoElement);

  await expect(harness).toHaveAttribute('data-duration', /^[78]\./);
  await video.evaluate(async (element: HTMLVideoElement) => {
    element.muted = true;
    await element.play();
    element.pause();
    await element.play();
  });

  await expect(harness).toHaveAttribute('data-first-plays', '1');
  await expect(harness).toHaveAttribute('data-cannot-play', '0');
});

test('VideoPlayer_WhenSourceIsNotAVideo_ShouldShowCannotPlayWithDownload', async ({ mount }) => {
  const screen = await mount(<VideoPlayerHarness src="/not-a-video.txt" />);

  await expect(screen.getByTestId(ids.videoCannotPlay)).toBeVisible();
  await expect(screen.getByTestId(ids.videoCannotPlayDownload)).toHaveAttribute(
    'href',
    '/not-a-video.txt',
  );
  await expect(screen.getByTestId(ids.videoCannotPlayDownload)).toHaveAttribute(
    'download',
    'checkout-repro.mp4',
  );
  await expect(screen.getByTestId('video-player-harness')).toHaveAttribute('data-cannot-play', '1');
});
