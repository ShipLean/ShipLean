import { expect, test } from '@playwright/experimental-ct-react';
import type { LinkDto } from '@shiplean/core/api/workItems';
import { priya, story } from '../../workItem/ct/fixtures';
import { stubApi } from '../../workItem/ct/stubApi';
import { attachment, stubSide } from '../../workItem/ct/stubSide';
import { workItemTestIds as itemIds } from '../../workItem/testIds';
import { meetingsLinksTestIds } from '../linksTestIds';
import { meetingsTestIds as ids } from '../testIds';
import { MeetingPanelsHarness } from '../ct/MeetingPanelsHarness';

// The meeting page's Links and Attachments slots on the CT phone project (390x844), in both themes. The work item Links
// editor and Attachments section are reused unchanged; these specs only prove the wrappers bind them to a meeting key.

const route = { hooksConfig: { route: '/p/SHIP/meetings/SHIP-2400' } };
const related: LinkDto = {
  id: 'l1',
  type: 'related',
  workItemId: 'w144',
  key: 'SHIP-144',
  title: 'Saved cards list',
  url: null,
  card: null,
  autoLinked: null,
};
const meeting = {
  ...story,
  key: 'SHIP-2400',
  title: 'Sprint 24 planning',
  type: { id: 'meeting', name: 'Meeting' },
  links: [related],
} as never;

const panels = <MeetingPanelsHarness meetingKey="SHIP-2400" />;

for (const theme of ['light', 'dark'] as const) {
  test(`LinksAndAttachments_When390Wide_ShouldFitTheWidth_${theme}`, async ({ mount, page }) => {
    await page.emulateMedia({ colorScheme: theme });
    await stubApi(page, meeting);
    await stubSide(page, priya, [attachment('a1', 'recording-notes.pdf', priya)], []);
    await mount(panels, route);

    await expect(page.getByTestId(itemIds.linkRow)).toContainText('SHIP-144');
    await expect(page.getByTestId(itemIds.attachmentsCount)).toHaveText('1');
    for (const slot of [ids.slotMeetingLinksPanel, ids.slotMeetingAttachments]) {
      const box = (await page.getByTestId(slot).boundingBox())!;
      expect(box.x).toBeGreaterThanOrEqual(0);
      expect(box.x + box.width).toBeLessThanOrEqual(390);
    }
    const overflow = await page.evaluate(
      () => document.documentElement.scrollWidth > document.documentElement.clientWidth,
    );
    expect(overflow).toBe(false);
  });
}

test('LinkRemove_WhenTapped_ShouldPatchTheMeetingAndShowTheRefreshedLinks', async ({
  mount,
  page,
}) => {
  const api = await stubApi(page, meeting);
  await stubSide(page, priya, [], []);
  await mount(panels, route);

  await page.getByTestId(itemIds.linkRemove).tap();

  await expect.poll(() => api.patches.length).toBe(1);
  expect(api.patches[0].changes.removeLinkIds).toEqual(['l1']);
  expect(api.patches[0].changes.addLinks).toEqual([]);
  expect(api.patches[0].expectedRevision).toBe((meeting as { revision: number }).revision);
});

test('LinkRemove_WhenTheWriteIsRefused_ShouldShowTheMessage', async ({ mount, page }) => {
  await stubApi(page, meeting, () => ({
    status: 409,
    body: { error: 'Someone else changed this meeting.', code: 'conflict' },
  }));
  await stubSide(page, priya, [], []);
  await mount(panels, route);

  await page.getByTestId(itemIds.linkRemove).tap();

  await expect(page.getByTestId(meetingsLinksTestIds.linksSaveError)).toContainText(
    'Someone else changed this meeting.',
  );
});
