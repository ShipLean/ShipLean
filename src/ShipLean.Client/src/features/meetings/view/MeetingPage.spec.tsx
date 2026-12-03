import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { appTestIds } from '../../../testIds';
import { componentTestIds } from '../../../components/testIds';
import { workItemTestIds as itemIds } from '../../workItem/testIds';
import { shotMeeting, shotMeetingWithTranscript } from '../ct/shotMeetings';
import { MEETING_ROUTE, stubMeetingPage } from '../ct/stubMeetingPage';
import { meetingsEditTestIds as editIds } from '../editTestIds';
import { meetingsViewTestIds as viewIds } from '../viewTestIds';
import { meetingsLinksTestIds } from '../linksTestIds';
import { meetingsTestIds as ids } from '../testIds';

test.use({ viewport: { width: 1440, height: 900 } });

const box = async (page: Parameters<Parameters<typeof test>[2]>[0]['page'], testId: string) =>
  (await page.getByTestId(testId).boundingBox())!;

test('MeetingPage_OnDesktop_ShouldSplitIntoAMainColumnAndARail', async ({ mount, page }) => {
  await stubMeetingPage(page);
  await mount(<AppRoutes />, MEETING_ROUTE);
  await expect(page.getByTestId(itemIds.linkRow)).toContainText('SHIP-144');

  const summary = await box(page, ids.slotMeetingSummary);
  const transcript = await box(page, ids.slotMeetingTranscript);
  const discussion = await box(page, meetingsLinksTestIds.slotMeetingDiscussion);
  const attendees = await box(page, ids.slotMeetingAttendees);
  const links = await box(page, ids.slotMeetingLinksPanel);
  const files = await box(page, ids.slotMeetingAttachments);
  const history = await box(page, ids.slotMeetingHistory);
  expect(transcript.y).toBeGreaterThan(summary.y);
  expect(discussion.y).toBeGreaterThan(transcript.y);
  for (const railed of [attendees, links, files, history]) {
    expect(railed.x).toBeGreaterThan(summary.x + summary.width - 1);
  }
  expect(links.y).toBeGreaterThan(attendees.y);
  expect(files.y).toBeGreaterThan(links.y);
  expect(history.y).toBeGreaterThan(files.y);
});

test('MeetingPage_OnDesktop_ShouldFillTheWindowSoTheRailBorderRunsToTheBottom', async ({
  mount,
  page,
}) => {
  await stubMeetingPage(page);
  await mount(<AppRoutes />, MEETING_ROUTE);
  await expect(page.getByTestId(itemIds.linkRow)).toContainText('SHIP-144');

  const split = await box(page, ids.split);
  const main = await box(page, appTestIds.shellMain);
  expect(split.y + split.height).toBeCloseTo(main.y + main.height, 0);
  // The page itself does not scroll: the columns do.
  expect(
    await page
      .getByTestId(appTestIds.shellMain)
      .evaluate((el) => el.scrollHeight - el.clientHeight),
  ).toBeLessThanOrEqual(0);
  const column = page.getByTestId(ids.split).locator('> div').first();
  const rail = page.getByTestId(ids.split).locator('> aside');
  for (const scroller of [column, rail]) {
    await expect(scroller).toHaveCSS('overflow-y', 'auto');
    const { height } = (await scroller.boundingBox())!;
    expect(height).toBeCloseTo(split.height, 0);
  }
});

test('SideMenu_OnTheMeetingPage_ShouldShowMeetingsAsTheActiveItem', async ({ mount, page }) => {
  await stubMeetingPage(page);
  await mount(<AppRoutes />, MEETING_ROUTE);

  await expect(page.getByTestId(ids.menuItem)).toHaveAttribute('aria-current', 'page');
});

test('MeetingPage_OnDesktop_ShouldDrawTheHeaderBorderTheColumnDividerAndSectionDividers', async ({
  mount,
  page,
}) => {
  await stubMeetingPage(page);
  await mount(<AppRoutes />, MEETING_ROUTE);
  await expect(page.getByTestId(itemIds.linkRow)).toContainText('SHIP-144');

  const wrapper = (testId: string) => page.getByTestId(testId).locator('xpath=..');
  expect(
    await wrapper(ids.slotMeetingHeader).evaluate((el) => getComputedStyle(el).borderBottomWidth),
  ).toBe('1px');
  for (const testId of [ids.slotMeetingSummary, ids.slotMeetingTranscript]) {
    expect(await wrapper(testId).evaluate((el) => getComputedStyle(el).borderBottomWidth)).toBe(
      '1px',
    );
  }
  expect(
    await page
      .getByTestId(ids.slotMeetingSummary)
      .locator('xpath=../..')
      .evaluate((el) => getComputedStyle(el).borderRightWidth),
  ).toBe('1px');
});

test('Summary_WhenEditIsChosenInTheHeaderToggle_ShouldSwapTheTextForTheEditorAndBack', async ({
  mount,
  page,
}) => {
  await stubMeetingPage(page);
  await mount(<AppRoutes />, MEETING_ROUTE);

  const toggle = page
    .getByTestId(ids.slotMeetingSummary)
    .getByRole('group', { name: 'Summary mode' });
  await expect(toggle.getByTestId(editIds.summaryView)).toHaveAttribute('aria-pressed', 'true');
  await expect(page.getByTestId(viewIds.summaryText)).toBeVisible();

  await toggle.getByTestId(editIds.summaryEdit).click();
  await expect(page.getByTestId(editIds.summaryInput)).toBeVisible();
  await expect(page.getByTestId(viewIds.summaryText)).toHaveCount(0);
  await expect(toggle.getByTestId(editIds.summaryEdit)).toHaveAttribute('aria-pressed', 'true');

  await toggle.getByTestId(editIds.summaryView).click();
  await expect(page.getByTestId(editIds.summaryInput)).toHaveCount(0);
  await expect(page.getByTestId(viewIds.summaryText)).toBeVisible();
});

test('Transcript_WhenTheSourceIsOther_ShouldNotNameIt', async ({ mount, page }) => {
  await stubMeetingPage(page, undefined, { ...shotMeeting, source: 'other' });
  await mount(<AppRoutes />, MEETING_ROUTE);

  const section = page.getByTestId(ids.slotMeetingTranscript);
  await expect(section.getByTestId(editIds.transcriptCounts)).toHaveText('16 lines · 273 words');
  await expect(section).not.toContainText('gave it');
});

test('Transcript_WhenCollapsed_ShouldShowCountsSourceAndTheOpeningLine', async ({
  mount,
  page,
}) => {
  await stubMeetingPage(page, undefined, shotMeeting);
  await mount(<AppRoutes />, MEETING_ROUTE);

  const section = page.getByTestId(ids.slotMeetingTranscript);
  await expect(section.getByTestId(editIds.transcriptCounts)).toHaveText('16 lines · 273 words');
  await expect(section).toContainText('As Plaud gave it');
  await expect(section.getByTestId(editIds.transcriptToggle)).toHaveText('Show');
  await expect(section.getByTestId(editIds.transcriptPreview)).toHaveText(
    "Collapsed: transcripts are long. Priya Shah opens with “Okay, we're recording. This is the Checkout v2 design review. Mei, do…”",
  );

  await section.getByTestId(editIds.transcriptToggle).click();
  await expect(section.getByTestId(editIds.transcriptToggle)).toHaveText('Hide');
  await expect(section.getByTestId(editIds.transcriptPreview)).toHaveCount(0);
});

test('Attendees_OnAMeeting_ShouldShowColouredAvatarsAndAQuietMakeText', async ({ mount, page }) => {
  await stubMeetingPage(page, undefined, shotMeeting);
  await mount(<AppRoutes />, MEETING_ROUTE);

  const attendees = page.getByTestId(ids.slotMeetingAttendees);
  const members = attendees.getByTestId(viewIds.attendeeMember);
  await expect(members).toHaveCount(4);
  const colour = await members
    .first()
    .getByTestId(componentTestIds.avatar)
    .evaluate((el) => getComputedStyle(el).backgroundColor);
  expect(colour).toBe('rgb(47, 127, 216)');

  const makeText = attendees.getByTestId(viewIds.attendeeMakeText).first();
  await expect(makeText).toHaveCSS('opacity', '0');
  await attendees.getByTestId(viewIds.attendee).first().hover();
  await expect(makeText).toHaveCSS('opacity', '1');
  await page.mouse.move(0, 0);
  await makeText.focus();
  await expect(makeText).toHaveCSS('opacity', '1');

  const text = attendees.getByTestId(viewIds.attendee).last();
  await expect(text).toContainText('Jordan (UX research)');
  await expect(text).toContainText('Text');
  await expect(text.getByTestId(viewIds.attendeeMatch)).toBeVisible();
});

test('Discussion_OnAMeeting_ShouldSayWhatAgentsNoteThere', async ({ mount, page }) => {
  await stubMeetingPage(page);
  await mount(<AppRoutes />, MEETING_ROUTE);

  await expect(
    page
      .getByTestId(meetingsLinksTestIds.slotMeetingDiscussion)
      .getByText('Agents note here what they did with the meeting'),
  ).toBeVisible();
});

test('History_OnAMeeting_ShouldShowEditedTranscriptWithoutWorkItemHints', async ({
  mount,
  page,
}) => {
  await stubMeetingPage(page);
  await mount(<AppRoutes />, MEETING_ROUTE);

  const history = page.getByTestId(ids.slotMeetingHistory);
  await expect(history.getByTestId(itemIds.revision)).toHaveCount(2);
  await expect(history.getByTestId(itemIds.revisionChange).first()).toHaveText('Transcriptedited');
  await expect(history.getByTestId(itemIds.historyHint)).toContainText('not kept anywhere');
  await expect(history.getByTestId(itemIds.historyHint)).not.toContainText('burndown');
});

for (const colour of ['light', 'dark'] as const) {
  test(`screenshot: MeetingPage_${colour}_desktop`, async ({ mount, page }) => {
    await page.emulateMedia({ colorScheme: colour, reducedMotion: 'reduce' });
    await stubMeetingPage(page, undefined, shotMeeting);
    await mount(<AppRoutes />, MEETING_ROUTE);
    await expect(page.getByTestId(itemIds.linkRow)).toContainText('SHIP-144');
    await expect(page).toHaveScreenshot(`meeting-page-${colour}.png`, { animations: 'disabled' });
  });

  test(`screenshot: MeetingPageTranscriptOpen_${colour}_desktop`, async ({ mount, page }) => {
    await page.emulateMedia({ colorScheme: colour, reducedMotion: 'reduce' });
    await stubMeetingPage(page, undefined, shotMeetingWithTranscript);
    await mount(<AppRoutes />, MEETING_ROUTE);
    await page.getByTestId(editIds.transcriptToggle).click();
    await expect(page.getByTestId(editIds.transcriptRow)).toHaveCount(6);
    await expect(page).toHaveScreenshot(`meeting-page-open-${colour}.png`, {
      animations: 'disabled',
    });
  });

  test(`screenshot: MeetingPageUnlinked_${colour}_desktop`, async ({ mount, page }) => {
    await page.emulateMedia({ colorScheme: colour, reducedMotion: 'reduce' });
    await stubMeetingPage(page, [], shotMeeting);
    await mount(<AppRoutes />, MEETING_ROUTE);
    await expect(page.getByTestId(meetingsLinksTestIds.unlinkedBanner)).toBeVisible();
    await expect(page).toHaveScreenshot(`meeting-page-unlinked-${colour}.png`, {
      animations: 'disabled',
    });
  });
}

test('UnlinkedBanner_OnTheMeetingPage_ShouldSitBetweenTheHeaderAndTheSplit', async ({
  mount,
  page,
}) => {
  await stubMeetingPage(page, []);
  await mount(<AppRoutes />, MEETING_ROUTE);

  const header = await box(page, ids.slotMeetingHeader);
  const banner = await box(page, meetingsLinksTestIds.unlinkedBanner);
  const split = await box(page, ids.split);
  expect(banner.y).toBeGreaterThanOrEqual(header.y + header.height);
  expect(split.y).toBeGreaterThanOrEqual(banner.y + banner.height);
});
