import { expect, test } from '@playwright/experimental-ct-react';
import { ritualsTestIds as ids } from '../testIds';
import { RitualsStatesHarness } from '../parts/ct/RitualsStatesHarness';

// The note of a project with no agent connection at 390 px: the action drops under the words when it doesn't fit, it is a
// touch-sized target, and nothing scrolls sideways. The 1000 px version is RitualsBlocked.spec.tsx.
for (const scheme of ['light', 'dark'] as const) {
  for (const canManage of [true, false]) {
    test(`RitualsBlocked_WhenOnAPhoneAndCanManageIs${canManage}_ShouldFitTheWidth_${scheme}`, async ({
      mount,
      page,
    }) => {
      await page.emulateMedia({ colorScheme: scheme });
      await mount(<RitualsStatesHarness which="blocked" canManage={canManage} />, {
        hooksConfig: { route: '/p/SHIP/rituals' },
      });

      await expect(page.getByTestId(ids.blocked)).toContainText('Rituals can’t start.');
      const sizes = await page.evaluate(() => ({
        scroll: document.documentElement.scrollWidth,
        client: document.documentElement.clientWidth,
      }));
      expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
      const note = (await page.getByTestId(ids.blocked).boundingBox())!;
      expect(note.width).toBe(390);
      if (canManage) {
        const action = (await page.getByTestId(ids.blockedAction).boundingBox())!;
        expect(action.height).toBeGreaterThanOrEqual(32);
        expect(action.x + action.width).toBeLessThanOrEqual(390);
      } else {
        await expect(page.getByTestId(ids.blockedAction)).toHaveCount(0);
      }
    });
  }
}
