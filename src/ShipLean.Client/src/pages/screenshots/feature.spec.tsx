import { expect } from '@playwright/experimental-ct-react';
import { attachmentTestIds } from '../../features/attachment/testIds';
import { featureTestIds } from '../../features/feature/testIds';
import { workItemTestIds } from '../../features/workItem/testIds';
import { checkoutV2, designView, staleCheckoutV2, stubFeaturePage } from './fixtures/feature';
import { stubRetros } from '../../features/retros/ct/retroFixtures';
import { feature as featureAsks } from '../../features/asks/ct/fixtures';
import { stubAsks } from '../../features/asks/ct/stubAsks';
import { asksTestIds } from '../../features/asks/testIds';
import { retrosTestIds } from '../../features/retros/testIds';
import { markedAttachments } from './fixtures/design';
import { stubDesignOn } from '../../features/feature/ct/stubDesign';
import { mockups, stubMockups } from '../../features/feature/mockups/ct/stubMockups';
import { pageShots, type Page } from './shoot';
import type { WorkItemDto } from '@shiplean/core/api/workItems';

const featureReady = async (page: Page) => {
  await expect(page.getByTestId(featureTestIds.statusBand)).toBeVisible();
  await expect(page.getByTestId(featureTestIds.linkCard).first()).toBeVisible();
  await expect(page.getByTestId(featureTestIds.railItem)).toHaveCount(4);
  await expect(page.getByTestId(featureTestIds.logCount)).toHaveText('3');
  // The attached image has loaded, so the baseline never catches it half drawn.
  await expect(page.getByTestId(workItemTestIds.description).locator('img')).toHaveJSProperty(
    'complete',
    true,
  );
  await expect(page.getByTestId(workItemTestIds.history)).toBeVisible();
};

const arrange = (item: WorkItemDto) => (page: Page) => stubFeaturePage(page, item);

const arrangeDecisions = async (page: Page) => {
  await stubFeaturePage(page, checkoutV2);
  await stubAsks(page, { ...featureAsks, workItemId: checkoutV2.id });
};

const decisionsReady = async (page: Page) => {
  await featureReady(page);
  await expect(page.getByTestId(asksTestIds.section).getByTestId(asksTestIds.loading)).toHaveCount(
    0,
  );
  await expect(page.getByTestId(asksTestIds.foldToggle)).toHaveAttribute('aria-expanded', 'true');
};

pageShots([
  {
    name: 'feature',
    route: '/p/SHIP/items/SHIP-100',
    shell: true,
    arrange: arrange(checkoutV2),
    ready: featureReady,
  },
  {
    name: 'feature-retros',
    route: '/p/SHIP/items/SHIP-100',
    shell: true,
    arrange: async (page) => {
      await stubFeaturePage(page, checkoutV2);
      await stubRetros(page);
    },
    ready: async (page) => {
      await featureReady(page);
      await expect(page.getByTestId(retrosTestIds.workItemRetroRow).first()).toBeVisible();
      await page.getByTestId(retrosTestIds.workItemRetroSection).scrollIntoViewIfNeeded();
    },
  },
  // Decisions waiting on the viewer: the tinted panel between Goal and Description, then the end of it.
  {
    name: 'feature-decisions',
    route: '/p/SHIP/items/SHIP-100',
    shell: true,
    arrange: arrangeDecisions,
    ready: decisionsReady,
  },
  {
    name: 'feature-decisions-end',
    route: '/p/SHIP/items/SHIP-100',
    shell: true,
    arrange: arrangeDecisions,
    ready: async (page) => {
      await decisionsReady(page);
      await page
        .getByTestId(workItemTestIds.description)
        .evaluate((element) => element.scrollIntoView({ block: 'center' }));
    },
  },
  {
    name: 'feature-stale',
    route: '/p/SHIP/items/SHIP-100',
    shell: true,
    arrange: arrange(staleCheckoutV2),
    ready: featureReady,
  },
  {
    name: 'feature-status-edit',
    route: '/p/SHIP/items/SHIP-100',
    shell: true,
    arrange: arrange(checkoutV2),
    ready: featureReady,
    act: async (page) => {
      await page.getByTestId(featureTestIds.statusEdit).click();
      await expect(page.getByTestId(featureTestIds.statusEditor)).toBeVisible();
    },
  },
  {
    name: 'attachment',
    route: `/p/SHIP/items/SHIP-100/attachments/${designView.attachment.id}`,
    shell: true,
    arrange: async (page) => {
      await stubFeaturePage(page, checkoutV2, designView);
    },
    ready: async (page) => {
      await expect(page.getByTestId(attachmentTestIds.name)).toHaveText('design-v0.2.md');
      await expect(page.getByTestId(attachmentTestIds.body)).toBeVisible();
      await expect(page.getByTestId(attachmentTestIds.body).locator('img')).toHaveJSProperty(
        'complete',
        true,
      );
    },
  },
  {
    name: 'design-feature',
    route: '/p/SHIP/items/SHIP-100',
    shell: true,
    arrange: async (page) => {
      await stubFeaturePage(page, checkoutV2);
      await stubDesignOn(page, true);
      await stubMockups(page, mockups(9, 1));
      await page.route('**/api/work-items/*/attachments', (route) =>
        route.fulfill({ json: markedAttachments }),
      );
    },
    ready: async (page) => {
      await expect(page.getByTestId(featureTestIds.statusBand)).toBeVisible();
      await expect(page.getByTestId(featureTestIds.mockupStripCount)).toHaveText(
        '9 screens and 1 page',
      );
      await expect(page.getByTestId(featureTestIds.railGroupMockup)).toBeVisible();
      await page.getByTestId(featureTestIds.mockupStrip).scrollIntoViewIfNeeded();
    },
  },
  {
    name: 'design-attach',
    route: '/p/SHIP/items/SHIP-100',
    shell: true,
    arrange: async (page) => {
      await stubFeaturePage(page, checkoutV2);
      await stubDesignOn(page, true);
      await stubMockups(page, mockups(9, 1));
      await page.route('**/api/work-items/*/attachments', (route) =>
        route.fulfill({ json: markedAttachments }),
      );
    },
    ready: async (page) => {
      await expect(page.getByTestId(featureTestIds.railGroupMockup)).toBeVisible();
      await expect(page.getByTestId(featureTestIds.mockupStripCount)).toBeVisible();
    },
    act: async (page) => {
      await page.getByTestId(featureTestIds.dropInput).setInputFiles([
        { name: 'home.light.png', mimeType: 'image/png', buffer: Buffer.alloc(5, 'x') },
        { name: 'home.dark.png', mimeType: 'image/png', buffer: Buffer.alloc(5, 'x') },
      ]);
      // The tick starts off; the design shows it on.
      await page.getByTestId(featureTestIds.dropMockupTick).check();
      await expect(page.getByTestId(featureTestIds.dropMockupTick)).toBeChecked();
    },
  },
]);
