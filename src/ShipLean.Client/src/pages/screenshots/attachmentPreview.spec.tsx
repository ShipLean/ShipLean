import { expect } from '@playwright/experimental-ct-react';
import { featureTestIds as ids } from '../../features/feature/testIds';
import { attachments, checkoutV2, stubFeaturePage } from './fixtures/feature';
import { pageShots, type Page } from './shoot';

// The image gallery dialog every work item opens from its attachment list. One image has no arrows; several step
// through, and a file between two images is not one of them. Regenerate with
// scripts/update-page-shots.sh src/pages/screenshots/attachmentPreview.spec.tsx.

const flow = attachments.find((file) => file.id === 'a-flow');
const images = flow
  ? [
      flow,
      {
        ...flow,
        id: 'a-picker',
        name: 'card-picker.svg',
        downloadUrl: '/api/attachments/a-picker/content',
      },
      {
        ...flow,
        id: 'a-receipt',
        name: 'receipt.svg',
        downloadUrl: '/api/attachments/a-receipt/content',
      },
    ]
  : [];

const picture = (fill: string, mark: string) =>
  `<svg xmlns="http://www.w3.org/2000/svg" width="640" height="360"><rect width="640" height="360" fill="${fill}"/><circle cx="320" cy="180" r="90" fill="${mark}"/></svg>`;

const arrangeSeveral = async (page: Page) => {
  await stubFeaturePage(page, checkoutV2);
  await page.route('**/api/work-items/*/attachments', (route) =>
    route.request().method() === 'GET'
      ? route.fulfill({
          json: [...attachments.filter((file) => file.id !== 'a-flow'), ...images],
        })
      : route.fallback(),
  );
  await page.route('**/api/attachments/a-picker/content', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'image/svg+xml',
      body: picture('#f4e4c8', '#d97706'),
    }),
  );
  await page.route('**/api/attachments/a-receipt/content', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'image/svg+xml',
      body: picture('#dbeafe', '#1d4ed8'),
    }),
  );
};

const railReady = (count: number) => async (page: Page) => {
  await expect(page.getByTestId(ids.railItem)).toHaveCount(count);
};

const openImage = async (page: Page, name: string) => {
  await page
    .getByTestId(ids.railItem)
    .filter({ hasText: name })
    .locator('button')
    .filter({ hasText: name })
    .click();
  const image = page.getByTestId(ids.imagePreviewImage);
  await expect(image).toHaveJSProperty('complete', true);
  await expect(image).not.toHaveJSProperty('naturalWidth', 0);
};

pageShots([
  {
    name: 'attachment-preview-one',
    route: '/p/SHIP/items/SHIP-100',
    shell: true,
    arrange: (page) => stubFeaturePage(page, checkoutV2),
    ready: railReady(4),
    act: async (page) => {
      await openImage(page, 'checkout-flow.svg');
      await expect(page.getByTestId(ids.imagePreviewPrev)).toHaveCount(0);
      await expect(page.getByTestId(ids.imagePreviewNext)).toHaveCount(0);
    },
  },
  {
    name: 'attachment-preview',
    route: '/p/SHIP/items/SHIP-100',
    shell: true,
    arrange: arrangeSeveral,
    ready: railReady(6),
    act: async (page) => {
      await openImage(page, 'checkout-flow.svg');
      await expect(page.getByTestId(ids.imagePreviewCounter)).toHaveText('1 of 3');
      await expect(page.getByTestId(ids.imagePreviewPrev)).toBeDisabled();
    },
  },
  {
    name: 'attachment-preview-last',
    route: '/p/SHIP/items/SHIP-100',
    shell: true,
    arrange: arrangeSeveral,
    ready: railReady(6),
    act: async (page) => {
      await openImage(page, 'checkout-flow.svg');
      await page.getByTestId(ids.imagePreviewNext).click();
      await page.getByTestId(ids.imagePreviewNext).click();
      await expect(page.getByTestId(ids.imagePreviewCounter)).toHaveText('3 of 3');
      await expect(page.getByTestId(ids.imagePreviewNext)).toBeDisabled();
      await expect(page.getByTestId(ids.imagePreviewImage)).toHaveJSProperty('complete', true);
    },
  },
]);
