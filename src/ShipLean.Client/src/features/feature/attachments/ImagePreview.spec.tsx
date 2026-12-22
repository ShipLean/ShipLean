import { expect, test } from '@playwright/experimental-ct-react';
import type { AttachmentDto } from '@shiplean/core/api/attachments';
import { componentTestIds } from '../../../components/testIds';
import { featureTestIds as ids } from '../testIds';
import { ImagePreview } from './ImagePreview';

const picture = (name: string, width: number, height: number): AttachmentDto => ({
  id: name,
  workItemId: 'w141',
  name,
  contentType: 'image/svg+xml',
  sizeBytes: 128,
  uploadedBy: null,
  createdAt: '2026-10-20T09:00:00+00:00',
  createdLabel: '2 days ago',
  downloadUrl: `data:image/svg+xml,${encodeURIComponent(
    `<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="${height}"><rect width="${width}" height="${height}" fill="#c4b5fd"/></svg>`,
  )}`,
  kind: 'image',
  replacedCount: 0,
  agentName: null,
  via: null,
  youtube: null,
  screenMockup: false,
  design: false,
});

test('ImagePreview_WhenThePictureFits_ShouldShowItAtItsOwnSize', async ({ mount, page }) => {
  await page.setViewportSize({ width: 1400, height: 900 });
  await mount(
    <ImagePreview images={[picture('wide.png', 960, 420)]} start={0} onClose={() => undefined} />,
  );

  const image = page.getByTestId(ids.imagePreviewImage);
  await expect(image).toHaveJSProperty('naturalWidth', 960);
  const size = await image.evaluate((img: HTMLImageElement) => ({
    width: Math.round(img.getBoundingClientRect().width),
    height: Math.round(img.getBoundingClientRect().height),
  }));
  expect(size).toEqual({ width: 960, height: 420 });

  const dialog = await page.getByTestId(componentTestIds.dialog).boundingBox();
  expect(dialog!.width).toBeGreaterThan(960);
  expect(dialog!.width).toBeLessThan(1400);
  expect(dialog!.height).toBeLessThan(900);
});

test('ImagePreview_WhenThePictureIsLargerThanThePage_ShouldScrollInsideTheDialog', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 800, height: 600 });
  await mount(
    <ImagePreview images={[picture('tall.png', 1400, 1600)]} start={0} onClose={() => undefined} />,
  );

  const image = page.getByTestId(ids.imagePreviewImage);
  await expect(image).toHaveJSProperty('naturalWidth', 1400);
  const size = await image.evaluate((img: HTMLImageElement) => ({
    width: Math.round(img.getBoundingClientRect().width),
    height: Math.round(img.getBoundingClientRect().height),
  }));
  expect(size).toEqual({ width: 1400, height: 1600 });

  const dialog = await page.getByTestId(componentTestIds.dialog).boundingBox();
  expect(dialog!.width).toBeLessThanOrEqual(800);
  expect(dialog!.height).toBeLessThanOrEqual(600);
  const scrolls = await image.evaluate((img) => {
    let el: HTMLElement | null = img.parentElement;
    while (el) {
      const style = getComputedStyle(el);
      const scrollsY = style.overflowY === 'auto' || style.overflowY === 'scroll';
      const scrollsX = style.overflowX === 'auto' || style.overflowX === 'scroll';
      if (
        (scrollsY && el.scrollHeight > el.clientHeight + 1) ||
        (scrollsX && el.scrollWidth > el.clientWidth + 1)
      ) {
        return true;
      }
      el = el.parentElement;
    }
    return false;
  });
  expect(scrolls).toBe(true);
});
