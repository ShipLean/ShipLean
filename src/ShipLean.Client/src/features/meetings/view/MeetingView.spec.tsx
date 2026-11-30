import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import type { MeetingDto, UpdateMeetingRequest } from '@shiplean/core/api/meetings';
import type { MemberDto } from '@shiplean/core/api/projects';
import fixture from '../../../../../ShipLean.TestSupport/DtoFixtures/meetings/meeting-with-transcript.json' with { type: 'json' };
import { MeetingViewHarness } from '../ct/MeetingViewHarness';
import { meetingsTestIds } from '../testIds';
import { meetingsViewTestIds as ids } from '../viewTestIds';

const meeting = fixture as MeetingDto;
const reads = { count: 0 };
const withSuggestion: MeetingDto = {
  ...meeting,
  attendees: [
    ...meeting.attendees.slice(0, 2),
    { position: 3, name: 'P. Shah (guest)', memberId: null, memberName: null },
  ],
};
const joel = {
  id: '0199f000-0000-7000-8000-000000000001',
  name: 'Joel Dickson',
  initials: 'JD',
  avatarColour: '#5e81ac',
  photoUrl: null,
};
const priya = {
  id: '00000001-0000-4000-8000-000000000002',
  name: 'Priya Shah',
  initials: 'PS',
  avatarColour: '#a3be8c',
  photoUrl: null,
};
const members: MemberDto[] = [
  { user: joel, email: 'j@example.com', role: 'admin', status: 'active' },
  { user: priya, email: 'p@example.com', role: 'member', status: 'active' },
];

async function stub(
  page: Page,
  patch: (request: UpdateMeetingRequest) => { status: number; body: unknown },
  served: MeetingDto = meeting,
) {
  const sent: UpdateMeetingRequest[] = [];
  reads.count = 0;
  await page.route('**/api/projects/p1/members', (route) => route.fulfill({ json: members }));
  await page.route('**/api/markdown/render', (route) =>
    route.fulfill({
      json: { html: '<p>Agreed to ship the <strong>vault contract</strong> first.</p>' },
    }),
  );
  await page.route('**/api/meetings/SHIP-2400*', (route) => {
    if (route.request().method() === 'PATCH') {
      const request = route.request().postDataJSON() as UpdateMeetingRequest;
      sent.push(request);
      const answer = patch(request);
      return route.fulfill({ status: answer.status, json: answer.body });
    }
    reads.count += 1;
    return route.fulfill({ json: served });
  });
  return sent;
}

test('MeetingView_WhenMeetingLoads_ShouldShowHeaderSummaryAndMixedAttendees', async ({
  mount,
  page,
}) => {
  await stub(page, () => ({ status: 200, body: meeting }));
  await mount(<MeetingViewHarness />);

  await expect(page.getByTestId(ids.headerTitle)).toHaveText('Sprint 24 planning');
  await expect(page.getByTestId(ids.headerDate)).toHaveText('Mon 19 Oct 2026');
  await expect(page.getByTestId(ids.headerTime)).toHaveText(', 09:10–09:55');
  await expect(page.getByTestId(ids.headerAddedAt)).toHaveText('Mon 19 Oct, 10:02');
  await expect(page.getByTestId(ids.headerDuration)).toHaveText('45 min');
  await expect(page.getByTestId(ids.headerSource)).toHaveText('Plaud');
  await expect(page.getByTestId(ids.summaryText)).toHaveText(
    'Agreed to ship the vault contract first.',
  );
  await expect(page.getByTestId(ids.attendeeMember)).toHaveCount(2);
  await expect(page.getByTestId(ids.attendeeText)).toHaveText('Speaker 3');
  await expect(page.getByTestId('editor-stub')).toBeAttached();
  await expect(page.getByTestId(meetingsTestIds.slotMeetingAttendees)).toBeVisible();
});

test('Attendees_WhenTextAttendeeMatched_ShouldSendTheMemberAtThatPosition', async ({
  mount,
  page,
}) => {
  const sent = await stub(page, () => ({ status: 200, body: meeting }));
  await mount(<MeetingViewHarness />);

  await page.getByTestId(ids.attendeeMatch).click();
  await page.getByTestId(ids.attendeeOption).filter({ hasText: priya.name }).click();

  await expect.poll(() => sent.length).toBe(1);
  expect(sent[0]).toMatchObject({
    revision: 3,
    summary: null,
    transcript: null,
    attendees: [{ position: 3, memberId: priya.id }],
  });
});

test('Attendees_WhenMemberMadeText_ShouldSendANullMember', async ({ mount, page }) => {
  const sent = await stub(page, () => ({ status: 200, body: meeting }));
  await mount(<MeetingViewHarness />);

  await page.getByTestId(ids.attendeeMakeText).first().click();

  await expect.poll(() => sent.length).toBe(1);
  expect(sent[0].attendees).toEqual([{ position: 1, memberId: null }]);
});

test('Attendees_WhenTheApiAnswers409_ShouldTellTheUserAndReload', async ({ mount, page }) => {
  await stub(page, () => ({
    status: 409,
    body: { error: 'Someone else changed this meeting.', code: 'conflict' },
  }));
  await mount(<MeetingViewHarness />);
  await expect.poll(() => reads.count).toBe(1);

  await page.getByTestId(ids.attendeeMatch).click();
  await page.getByTestId(ids.attendeeOption).filter({ hasText: priya.name }).click();

  await expect.poll(() => reads.count).toBeGreaterThan(1);
  await expect(page.getByTestId(ids.attendeesConflict)).toContainText(
    'Someone else changed this meeting.',
  );
});

test('Match_WhenTheNameFitsOneSurname_ShouldHighlightThatMemberAndNotApplyIt', async ({
  mount,
  page,
}) => {
  const sent = await stub(page, () => ({ status: 200, body: meeting }), withSuggestion);
  await mount(<MeetingViewHarness />);

  await page.getByTestId(ids.attendeeMatch).click();

  const options = page.getByTestId(ids.attendeeOption);
  await expect(options.filter({ hasText: priya.name })).toHaveAttribute('data-suggested', 'true');
  await expect(page.getByTestId(ids.attendeeSuggested)).toHaveText('Surname matches');
  await expect(options.filter({ hasText: joel.name })).not.toHaveAttribute(
    'data-suggested',
    'true',
  );
  expect(sent).toHaveLength(0);
});

test('Match_WhenKeepAsTextChosen_ShouldCloseTheMenuAndSendNothing', async ({ mount, page }) => {
  const sent = await stub(page, () => ({ status: 200, body: meeting }), withSuggestion);
  await mount(<MeetingViewHarness />);

  await page.getByTestId(ids.attendeeMatch).click();
  await page.getByTestId(ids.attendeeKeepText).click();

  await expect(page.getByTestId(ids.attendeeOption)).toHaveCount(0);
  await expect(page.getByTestId(ids.attendeeText)).toHaveText('P. Shah (guest)');
  expect(sent).toHaveLength(0);
});
