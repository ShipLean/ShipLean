import { expect, test } from '@playwright/experimental-ct-react';
import { attachmentTestIds as ids } from '../testIds';
import { VideoPlayerHarness } from './ct/VideoPlayerHarness';

test('VideoPlayer_WhenFixturePlays_ShouldReportMetadataAndTheFirstPlayOnce', async ({ mount }) => {
  const screen = await mount(<VideoPlayerHarness />);
  const harness = screen;
  const video = screen.getByTestId(ids.videoElement);

  await expect(harness).toHaveAttribute('data-duration', /^(7\.[5-9]|8)/);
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
  await expect(screen).toHaveAttribute('data-cannot-play', '1');
});

test('VideoPlayer_WhenSpaceIsPressed_ShouldPlayAndPauseAndFireTheFirstPlayOnce', async ({
  mount,
  page,
}) => {
  const screen = await mount(<VideoPlayerHarness />);
  const video = screen.getByTestId(ids.videoElement);
  await expect(screen).toHaveAttribute('data-duration', /^(7\.[5-9]|8)/);

  await screen.getByRole('group', { name: 'Media player' }).focus();
  await page.keyboard.press('Space');
  await expect.poll(() => video.evaluate((v: HTMLVideoElement) => v.paused)).toBe(false);
  await page.keyboard.press('Space');
  await expect.poll(() => video.evaluate((v: HTMLVideoElement) => v.paused)).toBe(true);
  await page.keyboard.press('Space');
  await expect.poll(() => video.evaluate((v: HTMLVideoElement) => v.paused)).toBe(false);

  await expect(screen).toHaveAttribute('data-first-plays', '1');
});

test('VideoPlayer_WhenSpeedIsChosen_ShouldOfferHalfToDoubleAndSetPlaybackRate', async ({
  mount,
  page,
}) => {
  const screen = await mount(<VideoPlayerHarness />);
  const video = screen.getByTestId(ids.videoElement);
  await screen.getByRole('group', { name: 'Media player' }).focus();
  await page.keyboard.press('Space');
  await expect.poll(() => video.evaluate((v: HTMLVideoElement) => v.paused)).toBe(false);

  await screen.getByRole('button', { name: 'Settings' }).click();
  await screen.getByRole('menuitem', { name: /^Speed/ }).click();

  const labels = await screen.getByRole('menuitemradio').allTextContents();
  expect(labels.map((label) => label.trim())).toEqual([
    '0.5×',
    '0.75×',
    '1×',
    '1.25×',
    '1.5×',
    '1.75×',
    '2×',
  ]);

  await screen.getByRole('menuitemradio', { name: '2×' }).click();
  await expect.poll(() => video.evaluate((v: HTMLVideoElement) => v.playbackRate)).toBe(2);
});

test('VideoPlayer_WhenMetadataLoads_ShouldReportEightSecondsAtTheFixtureSize', async ({
  mount,
}) => {
  const screen = await mount(<VideoPlayerHarness />);
  const video = screen.getByTestId(ids.videoElement);

  await expect(screen).toHaveAttribute('data-duration', /^(7\.[5-9]|8)/);
  const size = await video.evaluate((v: HTMLVideoElement) => `${v.videoWidth}x${v.videoHeight}`);
  await expect(screen).toHaveAttribute('data-size', size);
  expect(size).not.toBe('0x0');
});

test('VideoPlayer_WhenCannotPlay_ShouldShowTheMockCopyAndADownloadNamedAfterTheFile', async ({
  mount,
}) => {
  const screen = await mount(<VideoPlayerHarness src="/not-a-video.txt" />);
  const panel = screen.getByTestId(ids.videoCannotPlay);

  await expect(panel).toContainText("This browser can't play this video");
  await expect(panel).toContainText(
    "It may use a format your browser doesn't support, such as HEVC (H.265) from an iPhone. Download it to watch it in a video app, or re-export it as H.264 MP4.",
  );
  await expect(screen.getByTestId(ids.videoCannotPlayDownload)).toHaveText(
    'Download checkout-repro.mp4',
  );
  await expect(screen.getByTestId(ids.videoCannotPlayDownload)).toHaveAttribute(
    'download',
    'checkout-repro.mp4',
  );
  await expect(screen.getByRole('alertdialog')).toHaveCount(0);
});

for (const theme of ['light', 'dark'] as const) {
  test(`VideoPlayer_WhenPaused_ShouldMatchItsScreenshot_${theme}`, async ({ mount, page }) => {
    await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
    await page.setViewportSize({ width: 1200, height: 700 });
    const screen = await mount(<VideoPlayerHarness width={1100} />);
    await screen.getByTestId(ids.videoElement).evaluate(async (video: HTMLVideoElement) => {
      if (video.readyState < HTMLMediaElement.HAVE_CURRENT_DATA) {
        await new Promise((resolve) =>
          video.addEventListener('loadeddata', resolve, { once: true }),
        );
      }
      video.pause();
      video.currentTime = 0;
    });

    await expect(screen).toHaveScreenshot(`video-player-paused.${theme}.png`, {
      animations: 'disabled',
    });
  });
}
