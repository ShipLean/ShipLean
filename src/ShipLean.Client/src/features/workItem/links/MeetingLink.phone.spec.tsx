import { expect, test } from '@playwright/experimental-ct-react';
import type { LinkDto } from '@shiplean/core/api/workItems';
import { story } from '../ct/fixtures';
import { stubApi } from '../ct/stubApi';
import { WorkItemFormHarness } from '../ct/WorkItemFormHarness';
import { workItemTestIds as ids } from '../testIds';

// The Meetings group of the Links section on the CT phone project (390×844): rows at the touch size, a long title wraps, the
// date and ✕ stay in view, a tap opens the meeting. Design: feature-meetings.*.png (D24).

const route = { hooksConfig: { route: '/p/SHIP/items/SHIP-141' } };
const meetingLink = (id: string, key: string, title: string, label: string): LinkDto => ({
  id,
  type: 'related',
  workItemId: `m-${id}`,
  key,
  title,
  url: null,
  card: null,
  autoLinked: null,
  meeting: { startedAt: '2026-10-23T15:00:00+00:00', startedAtLabel: label, summary: null },
});
const links = [
  meetingLink(
    'l1',
    'SHIP-2401',
    'Vault rate limit: follow-up with payments and the platform team',
    'Fri 23 Oct',
  ),
  meetingLink('l2', 'SHIP-2400', 'Sprint 24 planning', 'Mon 19 Oct'),
];

for (const theme of ['light', 'dark'] as const) {
  test(`MeetingsGroup_AtPhoneWidth_ShouldFitWithTouchSizedRows_${theme}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
    await stubApi(page, { ...story, links });
    const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" realLinks />, route);

    await expect(screen.getByTestId(ids.linkMeetingsGroup)).toHaveText('Meetings');
    const rows = screen.getByTestId(ids.linkRow);
    await expect(rows).toHaveCount(2);
    for (const row of await rows.all()) {
      const box = (await row.boundingBox())!;
      expect(box.height).toBeGreaterThanOrEqual(32);
      expect(box.x + box.width).toBeLessThanOrEqual(390);
      for (const part of [ids.linkMeetingAt, ids.linkRemove]) {
        const inside = (await row.getByTestId(part).boundingBox())!;
        expect(inside.x + inside.width).toBeLessThanOrEqual(390);
      }
      expect((await row.getByTestId(ids.linkRemove).boundingBox())!.height).toBeGreaterThanOrEqual(
        32,
      );
    }
    const overflow = await page.evaluate(
      () => document.documentElement.scrollWidth > document.documentElement.clientWidth,
    );
    expect(overflow).toBe(false);
  });

  test(`screenshot: MeetingsGroup_${theme}_390`, async ({ mount, page }) => {
    await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
    await stubApi(page, { ...story, links });
    const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" realLinks />, route);
    await expect(screen.getByTestId(ids.linkRow)).toHaveCount(2);
    await expect(screen.getByTestId(ids.linkMeetingsGroup)).toBeVisible();
    await expect(page).toHaveScreenshot(`meeting-links-${theme}-390.png`, {
      animations: 'disabled',
    });
  });
}

test('MeetingLink_WhenTapped_ShouldGoToTheMeetingRoute', async ({ mount, page }) => {
  await stubApi(page, { ...story, links });
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" realLinks />, route);

  const title = screen.getByTestId(ids.linkMeeting).first();
  await expect(title).toHaveAttribute('href', '/p/SHIP/meetings/SHIP-2401');
  expect((await title.boundingBox())!.height).toBeGreaterThanOrEqual(32);
});
