import { expect, test } from '@playwright/experimental-ct-react';
import type { MeetingDto } from '@shiplean/core/api/meetings';
import fixture from '../../../../../ShipLean.TestSupport/DtoFixtures/meetings/meeting-with-transcript.json' with { type: 'json' };
import { MeetingViewHarness } from '../ct/MeetingViewHarness';
import { meetingsViewTestIds as ids } from '../viewTestIds';

test.use({ viewport: { width: 390, height: 844 } });

for (const theme of ['light', 'dark'] as const) {
  test(`MeetingView_At390Wide_ShouldNotScrollSideways_${theme}`, async ({ mount, page }) => {
    await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
    await page.route('**/api/projects/p1/members', (route) => route.fulfill({ json: [] }));
    await page.route('**/api/markdown/render', (route) =>
      route.fulfill({
        json: { html: '<p>Agreed to ship the <strong>vault contract</strong> first.</p>' },
      }),
    );
    await page.route('**/api/meetings/SHIP-2400*', (route) =>
      route.fulfill({ json: fixture as MeetingDto }),
    );
    await mount(<MeetingViewHarness />);
    await expect(page.getByTestId(ids.attendee)).toHaveCount(3);

    const overflow = await page.evaluate(
      () => document.documentElement.scrollWidth - window.innerWidth,
    );
    expect(overflow).toBeLessThanOrEqual(0);
  });

  test(`screenshot: MeetingView_${theme}_390`, async ({ mount, page }) => {
    await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
    await page.route('**/api/projects/p1/members', (route) => route.fulfill({ json: [] }));
    await page.route('**/api/markdown/render', (route) =>
      route.fulfill({
        json: { html: '<p>Agreed to ship the <strong>vault contract</strong> first.</p>' },
      }),
    );
    await page.route('**/api/meetings/SHIP-2400*', (route) =>
      route.fulfill({ json: fixture as MeetingDto }),
    );
    await mount(<MeetingViewHarness />);
    await expect(page.getByTestId(ids.attendee)).toHaveCount(3);
    await expect(page).toHaveScreenshot(`meeting-view-${theme}-390.png`);
  });
}
