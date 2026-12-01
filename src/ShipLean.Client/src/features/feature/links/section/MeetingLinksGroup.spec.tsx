import { expect, test } from '@playwright/experimental-ct-react';
import type { LinkCardsDto, WorkItemLinkRowDto } from '@shiplean/core/api/linkCards';
import { priya } from '../../../workItem/ct/fixtures';
import { stubApi } from '../../../workItem/ct/stubApi';
import { stubComments } from '../../../workItem/ct/stubDetails';
import { stubSide } from '../../../workItem/ct/stubSide';
import { WorkItemFormHarness } from '../../../workItem/ct/WorkItemFormHarness';
import { feature, linkCards, stubFeature } from '../../ct/stubFeature';
import { featureTestIds as ids } from '../../testIds';

const route = { hooksConfig: { route: '/p/SHIP/items/SHIP-100' } };

type StubbedPage = Parameters<typeof stubApi>[0] &
  Parameters<typeof stubSide>[0] &
  Parameters<typeof stubComments>[0] &
  Parameters<typeof stubFeature>[0];

const meetingRow = (
  n: number,
  title: string,
  startedAt: string,
  label: string,
  summary: string | null,
): WorkItemLinkRowDto => ({
  id: `m-link-${n}`,
  type: 'related',
  workItemId: `m-${n}`,
  key: `SHIP-${n}`,
  title,
  itemType: { id: 'meeting', name: 'Meeting' },
  state: { id: 'recorded', name: 'Recorded', category: 'completed' },
  meeting: { startedAt, startedAtLabel: label, summary },
});

// The fixture already holds one meeting row; these specs start from its plain work item rows.
const plain = linkCards.workItems.filter((row) => !row.meeting);

// Deliberately not in date order.
const withMeetings: LinkCardsDto = {
  ...linkCards,
  pages: linkCards.pages.filter((card) => !card.refreshDue),
  workItems: [
    ...plain,
    meetingRow(168, 'Sprint 24 planning', '2026-10-12T09:00:00+00:00', 'Mon 12 Oct', null),
    meetingRow(
      183,
      'Vault rate limit: follow-up',
      '2026-10-23T14:00:00+00:00',
      'Fri 23 Oct',
      'Agreed to raise the limit.',
    ),
    meetingRow(181, 'Checkout v2 design review', '2026-10-21T10:30:00+00:00', 'Wed 21 Oct', null),
  ],
};
const withoutMeetings: LinkCardsDto = {
  ...withMeetings,
  workItems: plain,
};

async function stubAll(page: StubbedPage, cards: LinkCardsDto, meetingsEnabled = true) {
  await stubApi(page, feature);
  await stubSide(page, priya, [], []);
  await stubComments(page, priya, []);
  await page.route('**/api/projects', (r) =>
    r.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify([
        {
          id: 'p1',
          key: 'SHIP',
          name: 'Shipping',
          role: 'admin',
          memberCount: 1,
          isOnlyAdmin: true,
          meetingsEnabled,
        },
      ]),
    }),
  );
  return stubFeature(page, { cards });
}

test('MeetingLinks_WhenLinked_ShouldListNewestFirstWithDateAndLink', async ({ mount, page }) => {
  await stubAll(page, withMeetings);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);
  const links = screen.getByTestId(ids.links);

  await expect(links.getByTestId(ids.linkMeetingsGroup)).toHaveText('Meetings');
  const rows = links.getByTestId(ids.linkMeetingRow);
  await expect(rows).toHaveCount(3);
  await expect(rows.nth(0)).toHaveAttribute('data-key', 'SHIP-183');
  await expect(rows.nth(1)).toHaveAttribute('data-key', 'SHIP-181');
  await expect(rows.nth(2)).toHaveAttribute('data-key', 'SHIP-168');
  await expect(rows.nth(0).getByTestId(ids.linkMeetingAt)).toHaveText('Fri 23 Oct');
  await expect(rows.nth(0).getByTestId(ids.linkMeeting)).toHaveAttribute(
    'href',
    '/p/SHIP/meetings/SHIP-183',
  );
  // The plain work item row stays in its own group, and meetings are not counted twice.
  await expect(links.getByTestId(ids.linkWorkItemRow)).toHaveCount(1);
  await expect(links.getByTestId(ids.linksCount)).toHaveText('8');
});

test('MeetingLinks_WhenMeetingHasSummary_ShouldShowItOnHoverAsTitle', async ({ mount, page }) => {
  await stubAll(page, withMeetings);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);
  const rows = screen.getByTestId(ids.linkMeetingRow);

  await expect(rows.nth(0).getByTestId(ids.linkMeeting)).toHaveAttribute(
    'title',
    'Agreed to raise the limit.',
  );
  await expect(rows.nth(1).getByTestId(ids.linkMeeting)).not.toHaveAttribute('title', /.+/);
});

test('MeetingLinks_WhenNoMeetingRows_ShouldHideTheGroup', async ({ mount, page }) => {
  await stubAll(page, withoutMeetings);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await expect(screen.getByTestId(ids.linkWorkItemRow)).toHaveCount(1);
  await expect(screen.getByTestId(ids.linkMeetingsGroup)).toHaveCount(0);
  await expect(screen.getByTestId(ids.linkMeetingRow)).toHaveCount(0);
});

test('MeetingLinks_WhenMeetingsAreOffForTheProject_ShouldHideGroupAndHeader', async ({
  mount,
  page,
}) => {
  await stubAll(page, withMeetings, false);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await expect(screen.getByTestId(ids.linkWorkItemRow)).toHaveCount(1);
  await expect(screen.getByTestId(ids.linkMeetingsGroup)).toHaveCount(0);
  await expect(screen.getByTestId(ids.linkMeetingRow)).toHaveCount(0);
  await expect(screen.getByTestId(ids.linksCount)).toHaveText('5');
});

for (const theme of ['light', 'dark'] as const) {
  test(`screenshot: MeetingLinks_${theme}`, async ({ mount, page }) => {
    await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
    await stubAll(page, withMeetings);
    const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);
    const group = screen.getByTestId(ids.linkMeetingRow).first();
    await expect(group).toBeVisible();

    await expect(screen.getByTestId(ids.links)).toHaveScreenshot(`meeting-links-${theme}.png`);
  });
}
