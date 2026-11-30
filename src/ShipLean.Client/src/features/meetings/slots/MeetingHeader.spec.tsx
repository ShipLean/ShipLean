import { expect, test } from '@playwright/experimental-ct-react';
import type { MeetingDto } from '@shiplean/core/api/meetings';
import fixture from '../../../../../ShipLean.TestSupport/DtoFixtures/meetings/meeting-with-transcript.json' with { type: 'json' };
import withoutExtras from '../../../../../ShipLean.TestSupport/DtoFixtures/meetings/meeting-without-transcript.json' with { type: 'json' };
import { meetingsViewTestIds as ids } from '../viewTestIds';
import { MeetingHeaderHarness } from '../ct/MeetingHeaderHarness';

const meeting = fixture as MeetingDto;

async function serve(page: import('playwright').Page, dto: MeetingDto) {
  await page.route('**/api/meetings/SHIP-2400*', (route) => route.fulfill({ json: dto }));
}

test('MeetingHeader_WhenAnAgentAddedIt_ShouldReadLikeTheMockUp', async ({ mount, page }) => {
  await serve(page, meeting);
  await mount(<MeetingHeaderHarness />);

  await expect(page.getByTestId(ids.headerDate)).toHaveText('Mon 19 Oct 2026');
  await expect(page.getByTestId(ids.headerTime)).toHaveText(', 09:10–09:55');
  await expect(page.getByTestId(ids.headerDuration)).toHaveText('45 min');
  await expect(page.getByTestId(ids.headerSource)).toHaveText('Plaud');
  await expect(page.getByTestId(ids.headerAdded)).toHaveText(
    'Added by Claude Code (claude.ai) through add_meeting, Mon 19 Oct, 10:02',
  );
  await expect(page.getByTestId(ids.headerAddedVia)).toHaveText('add_meeting');
});

test('MeetingHeader_WhenAPersonAddedIt_ShouldOmitTheTool', async ({ mount, page }) => {
  await serve(page, { ...(withoutExtras as MeetingDto), key: 'SHIP-2400' });
  await mount(<MeetingHeaderHarness />);

  await expect(page.getByTestId(ids.headerTime)).toHaveText(', 14:00');
  await expect(page.getByTestId(ids.headerAdded)).toHaveText(
    'Added by Joel Dickson, Wed 21 Oct, 14:30',
  );
  await expect(page.getByTestId(ids.headerAddedVia)).toHaveCount(0);
  await expect(page.getByTestId(ids.headerDuration)).toHaveCount(0);
});

for (const theme of ['light', 'dark'] as const) {
  test.describe(`at 390 wide, ${theme}`, () => {
    test.use({ viewport: { width: 390, height: 844 } });

    test(`MeetingHeader_At390Wide_ShouldNotScrollSideways_${theme}`, async ({ mount, page }) => {
      await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
      await serve(page, meeting);
      await mount(<MeetingHeaderHarness />);
      await expect(page.getByTestId(ids.headerAdded)).toBeVisible();

      const overflow = await page.evaluate(
        () => document.documentElement.scrollWidth - window.innerWidth,
      );
      expect(overflow).toBeLessThanOrEqual(0);
    });

    test(`screenshot: MeetingHeader_${theme}_390`, async ({ mount, page }) => {
      await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
      await serve(page, meeting);
      await mount(<MeetingHeaderHarness />);
      await expect(page.getByTestId(ids.headerAdded)).toBeVisible();
      await expect(page).toHaveScreenshot(`meeting-header-${theme}-390.png`);
    });
  });
}
