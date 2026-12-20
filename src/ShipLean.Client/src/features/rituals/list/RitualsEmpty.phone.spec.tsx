import { expect, test } from '@playwright/experimental-ct-react';
import { ritualsTestIds as ids } from '../testIds';
import { RitualsStatesHarness } from '../parts/ct/RitualsStatesHarness';

// The page of a project with no rituals at 390 px: the starters stack, each a touch-sized target, and nothing scrolls
// sideways. The 1000 px version is RitualsEmpty.spec.tsx.
for (const scheme of ['light', 'dark'] as const) {
  test(`RitualsEmpty_WhenAdminOnAPhone_ShouldStackTheStartersWithinTheWidth_${scheme}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: scheme });
    await mount(<RitualsStatesHarness which="empty" canManage />, {
      hooksConfig: { route: '/p/SHIP/rituals' },
    });

    await expect(page.getByTestId(ids.starter)).toHaveCount(3);
    let previousBottom = 0;
    for (let index = 0; index < 3; index += 1) {
      const box = (await page.getByTestId(ids.starter).nth(index).boundingBox())!;
      expect(box.height).toBeGreaterThanOrEqual(32);
      expect(box.x).toBeGreaterThanOrEqual(0);
      expect(box.x + box.width).toBeLessThanOrEqual(390);
      expect(box.y).toBeGreaterThanOrEqual(previousBottom);
      previousBottom = box.y + box.height;
    }
    const add = (await page.getByTestId(ids.newRitual).boundingBox())!;
    expect(add.height).toBeGreaterThanOrEqual(32);
    const sizes = await page.evaluate(() => ({
      scroll: document.documentElement.scrollWidth,
      client: document.documentElement.clientWidth,
    }));
    expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
  });

  test(`RitualsEmpty_WhenMemberOnAPhone_ShouldShowNoStarters_${scheme}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: scheme });
    await mount(<RitualsStatesHarness which="empty" canManage={false} />, {
      hooksConfig: { route: '/p/SHIP/rituals' },
    });

    await expect(page.getByTestId(ids.empty)).toContainText('No rituals yet');
    await expect(page.getByTestId(ids.starter)).toHaveCount(0);
    const sizes = await page.evaluate(() => ({
      scroll: document.documentElement.scrollWidth,
      client: document.documentElement.clientWidth,
    }));
    expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
  });
}
