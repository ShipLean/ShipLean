import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { workItemTestIds as itemIds } from '../../workItem/testIds';
import { MEETING_ROUTE, stubMeetingPage } from '../ct/stubMeetingPage';
import { meetingsLinksTestIds } from '../linksTestIds';
import { meetingsTestIds as ids } from '../testIds';

test.use({ viewport: { width: 390, height: 844 } });

const readingOrder = [
  ids.slotMeetingSummary,
  ids.slotMeetingAttendees,
  ids.slotMeetingLinksPanel,
  ids.slotMeetingAttachments,
  ids.slotMeetingTranscript,
  meetingsLinksTestIds.slotMeetingDiscussion,
  ids.slotMeetingHistory,
];

for (const colour of ['light', 'dark'] as const) {
  test(`MeetingPage_At390Wide_ShouldBeOneColumnInReadingOrder_${colour}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: colour, reducedMotion: 'reduce' });
    await stubMeetingPage(page);
    await mount(<AppRoutes />, MEETING_ROUTE);
    await expect(page.getByTestId(itemIds.linkRow)).toContainText('SHIP-144');

    let previousBottom = 0;
    for (const testId of readingOrder) {
      const slot = (await page.getByTestId(testId).boundingBox())!;
      expect(slot.y, testId).toBeGreaterThanOrEqual(previousBottom - 1);
      expect(slot.x + slot.width, testId).toBeLessThanOrEqual(390);
      previousBottom = slot.y + slot.height;
    }
    const overflow = await page.evaluate(
      () => document.documentElement.scrollWidth > document.documentElement.clientWidth,
    );
    expect(overflow).toBe(false);
  });

  test(`screenshot: MeetingPage_${colour}_390`, async ({ mount, page }) => {
    await page.emulateMedia({ colorScheme: colour, reducedMotion: 'reduce' });
    await stubMeetingPage(page);
    await mount(<AppRoutes />, MEETING_ROUTE);
    await expect(page.getByTestId(itemIds.linkRow)).toContainText('SHIP-144');
    await expect(page).toHaveScreenshot(`meeting-page-${colour}-390.png`, {
      animations: 'disabled',
    });
  });
}
