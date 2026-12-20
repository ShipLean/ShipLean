import { expect, test } from '@playwright/experimental-ct-react';
import { componentTestIds } from '../../../components/testIds';
import { touchTestIds } from '../../../touch/testIds';
import { ritualsTestIds as ids } from '../testIds';
import { RitualRunHarness } from './ct/RitualRunHarness';
import { runDetails } from './ct/runFixtures';
import { stubRun } from './ct/stubRun';

// The run in its card on a phone (390 px; design/screens/ritual-phone.light.png), in light and dark.
const route = { hooksConfig: { route: '/p/SHIP/rituals/r?run=1' } };

for (const scheme of ['light', 'dark'] as const) {
  test(`RitualRunPanel_WhenTheRunAsksAtPhoneWidth_ShouldFitWithBoxSendAndStopReachable_${scheme}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: scheme });
    await stubRun(page, runDetails.needsInput);
    await mount(<RitualRunHarness canManage />, route);

    for (const id of [ids.runReplyText, ids.runReplySend, ids.runStop]) {
      const box = (await page.getByTestId(id).boundingBox())!;
      expect(box.x).toBeGreaterThanOrEqual(0);
      expect(box.x + box.width).toBeLessThanOrEqual(390);
    }
    const sizes = await page.evaluate(() => ({
      scroll: document.documentElement.scrollWidth,
      client: document.documentElement.clientWidth,
    }));
    expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
  });

  test(`RitualRunPanel_WhenCompletedAtPhoneWidth_ShouldWrapTheHeaderAndNotScrollSideways_${scheme}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: scheme });
    await stubRun(page, runDetails.completed);
    await mount(<RitualRunHarness canManage />, route);

    await expect(page.getByTestId(ids.runClosing)).toBeVisible();
    const sizes = await page.evaluate(() => ({
      scroll: document.documentElement.scrollWidth,
      client: document.documentElement.clientWidth,
    }));
    expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
  });
}

test('RitualRunPanel_WhenTheRunAsksOnAPhone_ShouldGiveTheBoxSendAndStopATouchTarget', async ({
  mount,
  page,
}) => {
  await stubRun(page, runDetails.needsInput);
  await mount(<RitualRunHarness canManage />, route);

  for (const id of [ids.runReplyText, ids.runReplySend, ids.runStop]) {
    const box = (await page.getByTestId(id).boundingBox())!;
    expect(box.height, id).toBeGreaterThanOrEqual(32);
    expect(box.width, id).toBeGreaterThanOrEqual(32);
  }
});

test('RunStop_WhenAskedOnAPhone_ShouldFillTheScreenAndCancelWithTheCloseButton', async ({
  mount,
  page,
}) => {
  const stub = await stubRun(page, runDetails.working);
  await mount(<RitualRunHarness canManage />, route);

  await page.getByTestId(ids.runPanel).getByTestId(ids.runStop).click();
  await expect(page.getByTestId(componentTestIds.dialog)).toBeVisible();
  const confirm = (await page.getByTestId(ids.runStopConfirm).boundingBox())!;
  expect(confirm.height).toBeGreaterThanOrEqual(32);
  await page.getByTestId(touchTestIds.dialogClose).click();
  await expect(page.getByTestId(componentTestIds.dialog)).toHaveCount(0);
  expect(stub.calls('/stop')).toHaveLength(0);
});

// The mock-up's `.sess` on a phone is the one of the desktop: 14 px at the sides, 10 px between its parts, an 8 px corner, and
// the 12 px line of the page's 1.45.
test('RitualRunPanel_OnAPhone_ShouldPadFourteenWithTenPixelGapsAndAnEightPixelCorner', async ({
  mount,
  page,
}) => {
  await stubRun(page, runDetails.completed);
  await mount(<RitualRunHarness canManage />, route);

  const panel = page.getByTestId(ids.runPanel);
  await expect(panel).toHaveCSS('padding-left', '14px');
  await expect(panel).toHaveCSS('padding-right', '14px');
  await expect(panel).toHaveCSS('row-gap', '10px');
  await expect(panel).toHaveCSS('border-top-left-radius', '8px');
  await expect(panel).toHaveCSS('line-height', '17.4px');
  // The line beside the agent's name is 12 px, like the page's text.
  await expect(page.getByTestId(ids.runSession)).toHaveCSS('font-size', '12px');
});
