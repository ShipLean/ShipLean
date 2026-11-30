import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { workItemTestIds as itemIds } from '../../workItem/testIds';
import { meetingsViewTestIds as viewIds } from '../viewTestIds';
import { shotMeeting } from '../ct/shotMeetings';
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

test('Attendees_At390Wide_ShouldShowMakeTextWithoutHovering', async ({ mount, page }) => {
  await stubMeetingPage(page, undefined, shotMeeting);
  await mount(<AppRoutes />, MEETING_ROUTE);

  const buttons = page.getByTestId(viewIds.attendeeMakeText);
  await expect(buttons).toHaveCount(4);
  for (const button of await buttons.all()) {
    await expect(button).toHaveCSS('opacity', '1');
    expect((await button.boundingBox())?.height).toBeGreaterThanOrEqual(32);
  }
});

test('MeetingPage_At390Wide_ShouldBandEverySectionAndKeepTheSummaryToggleAtTheRight', async ({
  mount,
  page,
}) => {
  await stubMeetingPage(page, undefined, shotMeeting);
  await mount(<AppRoutes />, MEETING_ROUTE);

  const toggle = (await page.getByRole('group', { name: 'Summary mode' }).boundingBox())!;
  expect(toggle.x + toggle.width).toBeGreaterThan(390 - 24);
  expect(toggle.height).toBeGreaterThanOrEqual(32);
  for (const testId of [ids.slotMeetingSummary, ids.slotMeetingAttendees]) {
    const band = page.getByTestId(testId).locator('xpath=..');
    expect(await band.evaluate((el) => getComputedStyle(el).borderBottomWidth)).toBe('1px');
  }
});

test('MeetingPage_At390Wide_ShouldFlowAsOnePageWithNoColumnScrollers', async ({ mount, page }) => {
  await stubMeetingPage(page);
  await mount(<AppRoutes />, MEETING_ROUTE);
  await expect(page.getByTestId(itemIds.linkRow)).toContainText('SHIP-144');

  const split = page.getByTestId(ids.split);
  expect(await split.evaluate((el) => el.scrollHeight - el.clientHeight)).toBeLessThanOrEqual(0);
  const last = (await page.getByTestId(ids.slotMeetingHistory).boundingBox())!;
  const box = (await split.boundingBox())!;
  expect(box.y + box.height).toBeGreaterThanOrEqual(last.y + last.height - 1);
});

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
    await stubMeetingPage(page, undefined, shotMeeting);
    await mount(<AppRoutes />, MEETING_ROUTE);
    await expect(page.getByTestId(itemIds.linkRow)).toContainText('SHIP-144');
    await expect(page).toHaveScreenshot(`meeting-page-${colour}-390.png`, {
      animations: 'disabled',
    });
  });
}
