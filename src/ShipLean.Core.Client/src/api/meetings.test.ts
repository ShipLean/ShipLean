import { afterEach, describe, expect, test, vi } from 'vitest';
import added from '../../../ShipLean.TestSupport/DtoFixtures/meetings/add-meeting-result.json';
import errorBody from '../../../ShipLean.TestSupport/DtoFixtures/meetings/meetings-disabled-error.json';
import linked from '../../../ShipLean.TestSupport/DtoFixtures/meetings/linked-meeting.json';
import list from '../../../ShipLean.TestSupport/DtoFixtures/meetings/meeting-list.json';
import withTranscript from '../../../ShipLean.TestSupport/DtoFixtures/meetings/meeting-with-transcript.json';
import withoutTranscript from '../../../ShipLean.TestSupport/DtoFixtures/meetings/meeting-without-transcript.json';
import requests from '../../../ShipLean.TestSupport/DtoFixtures/meetings/requests.json';
import { apiErrorCodes, type ApiError } from './client';
import {
  addMeeting,
  getMeeting,
  listMeetings,
  updateMeeting,
  type AddMeetingRequest,
  type AddMeetingResultDto,
  type LinkedMeetingDto,
  type MeetingDto,
  type MeetingListDto,
  type UpdateMeetingRequest,
} from './meetings';
import { sent, stubFetch } from '../test-support/fetchStub';

// Typecheck fails if a fixture lacks a field, has one of the wrong type, or has one the type doesn't declare.
type DeepWiden<T> = T extends string
  ? string
  : T extends number
    ? number
    : T extends boolean
      ? boolean
      : T extends readonly (infer U)[]
        ? DeepWiden<U>[]
        : T extends object
          ? { [K in keyof T]: DeepWiden<T[K]> }
          : T;

type NoExtraKeys<U, T> = U extends readonly (infer UE)[]
  ? T extends readonly (infer TE)[]
    ? NoExtraKeys<UE, TE>[]
    : U
  : U extends object
    ? T extends object
      ? { [K in keyof U]: K extends keyof T ? NoExtraKeys<U[K], T[K]> : never }
      : U
    : U;

function typed<T>() {
  return <U extends DeepWiden<T>>(value: U & NoExtraKeys<U, DeepWiden<T>>): DeepWiden<T> => value;
}

test('meetings_ShouldTypeEveryFixture', () => {
  const full = typed<MeetingDto>()(withTranscript);
  const bare = typed<MeetingDto>()(withoutTranscript);
  const meetings = typed<MeetingListDto>()(list);
  const result = typed<AddMeetingResultDto>()(added);
  const links = typed<LinkedMeetingDto[]>()(linked);
  typed<AddMeetingRequest>()(requests.add);
  typed<AddMeetingRequest>()(requests.addMinimal);
  typed<UpdateMeetingRequest>()(requests.update);
  const refusal = typed<ApiError>()(errorBody);

  expect(full.attendees.map((a) => a.memberId === null)).toEqual([false, false, true]);
  expect(bare.hasTranscript).toBe(false);
  expect(meetings.total).toBe(meetings.items.length);
  expect(meetings.textAttendees).toEqual(['Matt (Contoso)', 'Speaker 3']);
  expect(result.attendeeMatches.map((m) => m.matched)).toEqual([true, false, false]);
  expect(links).toHaveLength(2);
  expect(refusal.code).toBe('meetings_disabled');
  expect(apiErrorCodes).toContain(refusal.code);
});

describe('meetings client', () => {
  afterEach(() => vi.unstubAllGlobals());
  const json = (body: unknown) =>
    stubFetch(
      new Response(JSON.stringify(body), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      }),
    );

  test('listMeetings_WhenFiltered_ShouldSendOnlyTheSetFilters', async () => {
    const fetchStub = json(list);

    await listMeetings('proj', { attendee: 'Sam Rivera', unlinked: true, words: 'vault' });

    expect(sent(fetchStub).url).toBe(
      '/api/projects/proj/meetings?attendee=Sam+Rivera&words=vault&unlinked=true',
    );
    expect(sent(fetchStub).method).toBe('GET');
  });

  test('listMeetings_WhenFilteredByExternalId_ShouldSendIt', async () => {
    const fetchStub = json(list);

    await listMeetings('proj', { externalId: 'rec-41b9e0' });

    expect(sent(fetchStub).url).toBe('/api/projects/proj/meetings?externalId=rec-41b9e0');
  });

  test('addMeeting_ShouldPostTheRequestToTheProject', async () => {
    const fetchStub = json(added);

    await addMeeting('proj', requests.add as AddMeetingRequest);

    expect(sent(fetchStub).url).toBe('/api/projects/proj/meetings');
    expect(sent(fetchStub).method).toBe('POST');
    expect(sent(fetchStub).body).toEqual(requests.add);
  });

  test('getMeeting_WhenTranscriptAsked_ShouldAddTheQuery', async () => {
    const fetchStub = json(withTranscript);

    await getMeeting('SHIP-2400', true);

    expect(sent(fetchStub).url).toBe('/api/meetings/SHIP-2400?includeTranscript=true');
  });

  test('updateMeeting_ShouldPatchTheKey', async () => {
    const fetchStub = json(withTranscript);

    await updateMeeting('SHIP-2400', requests.update);

    expect(sent(fetchStub).url).toBe('/api/meetings/SHIP-2400');
    expect(sent(fetchStub).method).toBe('PATCH');
    expect(sent(fetchStub).body).toEqual(requests.update);
  });
});
