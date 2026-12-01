import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, type ReactNode } from 'react';
import { createRoot } from 'react-dom/client';
import { beforeEach, expect, test, vi } from 'vitest';
import type { MeetingDto, UpdateMeetingRequest } from '@shiplean/core/api/meetings';
import listFixture from '../../../../../ShipLean.TestSupport/DtoFixtures/meetings/meeting-list.json' with { type: 'json' };
import meetingFixture from '../../../../../ShipLean.TestSupport/DtoFixtures/meetings/meeting-without-transcript.json' with { type: 'json' };
import disabledFixture from '../../../../../ShipLean.TestSupport/DtoFixtures/meetings/meetings-disabled-error.json' with { type: 'json' };

// The fetch layer of @shiplean/core: every meeting call goes through api.get / api.patch.
const api = vi.hoisted(() => ({ get: vi.fn(), patch: vi.fn() }));
vi.mock('@shiplean/core/api/client', async (original) => ({
  ...(await original<typeof import('@shiplean/core/api/client')>()),
  api,
}));

const { ApiRequestError } = await import('@shiplean/core/api/client');
const { meetingsKeys } = await import('@shiplean/core/api/meetings');
const { useMeetings } = await import('./useMeetings');
const { useMeeting } = await import('./useMeeting');
const { useUpdateMeeting } = await import('./useUpdateMeeting');

const meeting = meetingFixture as MeetingDto;
const request: UpdateMeetingRequest = {
  revision: meeting.revision,
  title: 'Renamed',
  startedAt: null,
  durationMinutes: null,
  source: null,
  summary: null,
  transcript: null,
  attendees: null,
};

let client: QueryClient;
beforeEach(() => {
  api.get.mockReset();
  api.patch.mockReset();
  client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
});

// Mounts a hook and returns what it last returned.
async function render<T>(use: () => T) {
  const result: { current: T | undefined } = { current: undefined };
  function Probe() {
    result.current = use();
    return null;
  }
  const wrap = (node: ReactNode) => (
    <QueryClientProvider client={client}>{node}</QueryClientProvider>
  );
  await act(async () => {
    createRoot(document.createElement('div')).render(wrap(<Probe />));
  });
  return result as { current: T };
}

// Waits, inside act, for the hook's query to have answered (data or an error).
const settle = (hook: { current: { data?: unknown; error: unknown } }) =>
  act(async () => {
    await vi.waitFor(() =>
      expect(hook.current.data !== undefined || hook.current.error !== null).toBe(true),
    );
  });

test('useMeetings_WhenAskedForAFilter_ShouldGetTheListWithTheFilter', async () => {
  api.get.mockResolvedValue(listFixture);
  const hook = await render(() => useMeetings('p1', { words: 'vendor', unlinked: true }));
  await settle(hook);

  expect(api.get).toHaveBeenCalledWith('/api/projects/p1/meetings?words=vendor&unlinked=true');
  expect(hook.current.data?.items[0].key).toBe('SHIP-2401');
  expect(client.getQueryData(meetingsKeys.list('p1', { words: 'vendor', unlinked: true }))).toBe(
    listFixture,
  );
});

test('useMeeting_WhenTranscriptAsked_ShouldGetItAndKeepItApartFromTheOtherRead', async () => {
  api.get.mockResolvedValue(meeting);
  const hook = await render(() => useMeeting('SHIP-2400', true));
  await settle(hook);

  expect(api.get).toHaveBeenCalledWith('/api/meetings/SHIP-2400?includeTranscript=true');
  expect(hook.current.data?.key).toBe(meeting.key);
  expect(client.getQueryData(meetingsKeys.one('SHIP-2400', true))).toBe(meeting);
  expect(client.getQueryData(meetingsKeys.one('SHIP-2400', false))).toBeUndefined();
});

test('useMeeting_WhenTheProjectHasMeetingsOff_ShouldFailWithTheDisabledCode', async () => {
  api.get.mockRejectedValue(
    new ApiRequestError(disabledFixture.error, 403, 'meetings_disabled', disabledFixture),
  );
  const hook = await render(() => useMeeting('SHIP-2400'));
  await settle(hook);

  expect((hook.current.error as InstanceType<typeof ApiRequestError>).code).toBe(
    'meetings_disabled',
  );
});

test('useUpdateMeeting_WhenSaved_ShouldPatchAndInvalidateTheMeetingAndTheLists', async () => {
  api.patch.mockResolvedValue({ ...meeting, title: 'Renamed' });
  client.setQueryData(meetingsKeys.one(meeting.key, false), meeting);
  client.setQueryData(meetingsKeys.one(meeting.key, true), meeting);
  client.setQueryData(meetingsKeys.list('p1', {}), listFixture);
  client.setQueryData(['projects', 'p1', 'retros'], 'untouched');
  client.setQueryData(meetingsKeys.list('p2', {}), listFixture);
  const hook = await render(() => useUpdateMeeting('p1', meeting.key));

  let result: unknown;
  await act(async () => {
    result = await hook.current.mutateAsync(request);
  });

  expect(api.patch).toHaveBeenCalledWith(`/api/meetings/${meeting.key}`, request);
  expect(result).toEqual({ kind: 'saved', meeting: { ...meeting, title: 'Renamed' } });
  expect(client.getQueryState(meetingsKeys.one(meeting.key, false))?.isInvalidated).toBe(true);
  expect(client.getQueryState(meetingsKeys.one(meeting.key, true))?.isInvalidated).toBe(true);
  expect(client.getQueryState(meetingsKeys.list('p1', {}))?.isInvalidated).toBe(true);
  expect(client.getQueryState(['projects', 'p1', 'retros'])?.isInvalidated).toBe(false);
  expect(client.getQueryState(meetingsKeys.list('p2', {}))?.isInvalidated).toBe(false);
});

test('useUpdateMeeting_WhenTheRevisionIsStale_ShouldReturnAConflictResultInsteadOfThrowing', async () => {
  api.patch.mockRejectedValue(
    new ApiRequestError('Someone else changed this meeting.', 409, 'conflict', {}),
  );
  const hook = await render(() => useUpdateMeeting('p1', meeting.key));

  let result: unknown;
  await act(async () => {
    result = await hook.current.mutateAsync(request);
  });

  expect(result).toEqual({ kind: 'conflict', message: 'Someone else changed this meeting.' });
});

test('useUpdateMeeting_WhenRefusedForAnotherReason_ShouldThrow', async () => {
  const refusal = new ApiRequestError('Meetings are turned off.', 403, 'meetings_disabled');
  api.patch.mockRejectedValue(refusal);
  const hook = await render(() => useUpdateMeeting('p1', meeting.key));

  await act(async () => {
    await expect(hook.current.mutateAsync(request)).rejects.toBe(refusal);
  });
});
