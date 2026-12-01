import { expect, test } from '@playwright/experimental-ct-react';
import type { LinkCardsDto } from '@shiplean/core/api/linkCards';
import { priya } from '../../workItem/ct/fixtures';
import { stubApi } from '../../workItem/ct/stubApi';
import { stubComments } from '../../workItem/ct/stubDetails';
import { stubSide } from '../../workItem/ct/stubSide';
import { WorkItemFormHarness } from '../../workItem/ct/WorkItemFormHarness';
import { feature, linkCards, stubFeature } from '../ct/stubFeature';
import { featureTestIds as ids } from '../testIds';

// The Meetings group in the Feature's Links on the CT phone project (390×844).

const route = { hooksConfig: { route: '/p/SHIP/items/SHIP-100' } };

const cards: LinkCardsDto = {
  ...linkCards,
  pages: linkCards.pages.filter((card) => !card.refreshDue),
  workItems: [
    ...linkCards.workItems.filter((row) => !row.meeting),
    {
      id: 'm-link-1',
      type: 'related',
      workItemId: 'm-1',
      key: 'SHIP-183',
      title: 'Vault rate limit: follow-up with payments and the platform team',
      itemType: { id: 'meeting', name: 'Meeting' },
      state: { id: 'recorded', name: 'Recorded', category: 'completed' },
      meeting: {
        startedAt: '2026-10-23T14:00:00+00:00',
        startedAtLabel: 'Fri 23 Oct',
        summary: 'Agreed to raise the limit.',
      },
    },
  ],
};

async function open(
  page: Parameters<typeof stubApi>[0] &
    Parameters<typeof stubSide>[0] &
    Parameters<typeof stubComments>[0] &
    Parameters<typeof stubFeature>[0],
) {
  await stubApi(page, feature);
  await stubSide(page, priya, [], []);
  await stubComments(page, priya, []);
  await stubFeature(page, { cards });
}

test('MeetingLinks_WhenTouch_ShouldHaveTouchTargetAndNotWidenThePage', async ({ mount, page }) => {
  await open(page);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);
  const row = screen.getByTestId(ids.linkMeetingRow);
  await expect(row).toHaveCount(1);

  expect((await row.boundingBox())!.height).toBeGreaterThanOrEqual(32);
  expect((await row.getByTestId(ids.linkMeeting).boundingBox())!.height).toBeGreaterThanOrEqual(32);
  await expect(row.getByTestId(ids.linkMeetingAt)).toHaveText('Fri 23 Oct');
  const { scrollWidth, clientWidth } = await page.evaluate(() => ({
    scrollWidth: document.documentElement.scrollWidth,
    clientWidth: document.documentElement.clientWidth,
  }));
  expect(scrollWidth).toBeLessThanOrEqual(clientWidth);
});

for (const theme of ['light', 'dark'] as const) {
  test(`screenshot: MeetingLinks_${theme}_390`, async ({ mount, page }) => {
    await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
    await open(page);
    const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);
    await expect(screen.getByTestId(ids.linkMeetingRow)).toBeVisible();

    await expect(screen.getByTestId(ids.links)).toHaveScreenshot(`meeting-links-${theme}-390.png`);
  });
}
