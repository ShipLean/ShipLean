import type { Page } from 'playwright';
import type { MeetingDto } from '@shiplean/core/api/meetings';
import type { WorkItemDto } from '@shiplean/core/api/workItems';
import fixture from '../../../../../ShipLean.TestSupport/DtoFixtures/meetings/meeting-with-transcript.json' with { type: 'json' };
import { stubShell } from '../../../pages/screenshots/shellStub';
import { meetingsOnShell } from './meetingsShell';
import { priya, story } from '../../workItem/ct/fixtures';
import { stubApi } from '../../workItem/ct/stubApi';
import { comment, stubComments } from '../../workItem/ct/stubDetails';
import { attachment, change, revision, stubSide } from '../../workItem/ct/stubSide';

export const MEETING_ROUTE = {
  hooksConfig: { fullWindow: true, route: '/p/SHIP/meetings/SHIP-2400' },
};

export const meetingItem: WorkItemDto = {
  ...story,
  key: 'SHIP-2400',
  title: 'Sprint 24 planning',
  type: { id: 'meeting', name: 'Meeting' },
  links: [
    {
      id: 'l1',
      type: 'related',
      workItemId: 'w144',
      key: 'SHIP-144',
      title: 'Saved cards list',
      url: null,
      card: null,
      autoLinked: null,
    },
  ],
};

// Everything the whole meeting page reads: the shell, the meeting, its work item (links, comments), files and history,
// with a transcript edit in the history.
export async function stubMeetingPage(
  page: Page,
  links = meetingItem.links,
  meeting: MeetingDto = fixture as MeetingDto,
) {
  await stubShell(page, meetingsOnShell);
  await stubApi(page, { ...meetingItem, links });
  // The work item stubs answer the members read with their own two people: the shell's members answer it instead.
  await page.route('**/api/projects/p1/members', (route) =>
    route.fulfill({ json: meetingsOnShell.members }),
  );
  await stubSide(
    page,
    priya,
    [attachment('a1', 'recording-notes.pdf', priya)],
    [
      revision(2, priya, [
        { field: 'transcript', from: null, to: null, fromLabel: null, toLabel: 'edited' },
      ]),
      revision(1, priya, [change('title', 'Sprint planning', 'Sprint 24 planning')]),
    ],
  );
  await stubComments(page, priya, [
    comment('c1', priya, 'Recorded D4 on SHIP-101 from this meeting.'),
  ]);
  await page.route('**/api/markdown/render', (route) =>
    route.fulfill({
      json: { html: '<p>Agreed to ship the <strong>vault contract</strong> first.</p>' },
    }),
  );
  await page.route('**/api/meetings/SHIP-2400*', (route) => route.fulfill({ json: meeting }));
}
