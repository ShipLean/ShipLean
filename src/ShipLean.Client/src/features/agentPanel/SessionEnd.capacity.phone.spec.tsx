import { expect, test } from '@playwright/experimental-ct-react';
import { atCapacityPanel, capacityPanel } from './ct/capacityFixtures';
import { mountPanel, stubPanel } from './ct/capacityStubs';
import { agentPanelTestIds as ids } from './testIds';

// The capacity end on a phone (mock-up B4) at 390×844 with touch.

test('SessionEnd_WhenCapacityOnAPhone_ShouldNotScrollSidewaysAndKeepRetryTouchSized', async ({
  mount,
  page,
}) => {
  await stubPanel(page, capacityPanel);
  const screen = await mountPanel(mount, page);

  const retry = screen.getByTestId(ids.retry);
  await expect(retry).toBeVisible();
  const overflow = await page.evaluate(() => ({
    scroll: document.documentElement.scrollWidth,
    client: document.documentElement.clientWidth,
  }));
  expect(overflow.scroll).toBeLessThanOrEqual(overflow.client);
  const box = await retry.boundingBox();
  expect(box!.height).toBeGreaterThanOrEqual(32);
  expect(box!.width).toBeGreaterThanOrEqual(32);
});

test('SessionEnd_WhenAtCapacityOnAPhone_ShouldShowTheMessageWithNoStart', async ({
  mount,
  page,
}) => {
  await stubPanel(page, atCapacityPanel);
  const screen = await mountPanel(mount, page);

  await expect(screen.getByTestId(ids.startBlocked)).toBeVisible();
  await expect(screen.getByTestId(ids.start)).toHaveCount(0);
  const overflow = await page.evaluate(() => ({
    scroll: document.documentElement.scrollWidth,
    client: document.documentElement.clientWidth,
  }));
  expect(overflow.scroll).toBeLessThanOrEqual(overflow.client);
});
