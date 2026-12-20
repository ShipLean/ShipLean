import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, useEffect } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import type { RitualSchedule, RitualSchedulePreviewDto } from '@shiplean/core/api/rituals';
import { ritualFixtures } from '../fixtures';

interface Call {
  schedule: RitualSchedule;
  resolve: (answer: RitualSchedulePreviewDto) => void;
  reject: () => void;
}
const calls = vi.hoisted(() => [] as Call[]);

vi.mock('@shiplean/core/api/rituals', async (original) => ({
  ...(await original<typeof import('@shiplean/core/api/rituals')>()),
  previewRitualSchedule: vi.fn(
    (_projectId: string, schedule: RitualSchedule) =>
      new Promise<RitualSchedulePreviewDto>((resolve, reject) => {
        calls.push({ schedule, resolve, reject: () => reject(new Error('offline')) });
      }),
  ),
}));

const { useSchedulePreview } = await import('./useSchedulePreview');

const first = ritualFixtures.form.ritual!.schedule;
const second: RitualSchedule = { ...first, time: '09:30' };
const secondAnswer: RitualSchedulePreviewDto = {
  ...ritualFixtures.preview,
  text: 'Weekdays at 09:30',
};
const failure: RitualSchedulePreviewDto = {
  error: 'Runs must be at least 1 hour apart.',
  cron: null,
  text: null,
  nextRuns: [],
};

let root: Root;
const queryClient = new QueryClient();
const seen: { value?: ReturnType<typeof useSchedulePreview> } = {};
const latest = () => seen.value!;

function Probe({ schedule }: { schedule: RitualSchedule }) {
  const preview = useSchedulePreview('p1', schedule);
  useEffect(() => {
    seen.value = preview;
  });
  return null;
}

const show = (schedule: RitualSchedule) =>
  act(async () => {
    root.render(
      <QueryClientProvider client={queryClient}>
        <Probe schedule={schedule} />
      </QueryClientProvider>,
    );
  });
const wait = (ms: number) => act(async () => void (await vi.advanceTimersByTimeAsync(ms)));

beforeEach(() => {
  (globalThis as { IS_REACT_ACT_ENVIRONMENT?: boolean }).IS_REACT_ACT_ENVIRONMENT = true;
  vi.useFakeTimers();
  calls.length = 0;
  root = createRoot(document.createElement('div'));
});

afterEach(() => {
  act(() => root.unmount());
  vi.useRealTimers();
});

test('useSchedulePreview_WhenTheScheduleChangesQuickly_ShouldAskOnceAfter300msFromTheLastChange', async () => {
  await show(first);
  await wait(250);
  await show(second);
  await wait(250);
  expect(calls).toHaveLength(0);

  await wait(50);

  expect(calls).toHaveLength(1);
  expect(calls[0].schedule).toEqual(second);
});

test('useSchedulePreview_WhenAnAnswerComesBackAfterANewChange_ShouldIgnoreIt', async () => {
  await show(first);
  await wait(300);
  await show(second);
  await wait(300);
  expect(calls).toHaveLength(2);

  await act(async () => calls[1].resolve(secondAnswer));
  await act(async () => calls[0].resolve(ritualFixtures.preview));

  expect(latest().preview?.text).toBe('Weekdays at 09:30');
});

test('useSchedulePreview_WhenTheNextAnswerIsPending_ShouldKeepTheLastGoodPreview', async () => {
  await show(first);
  await wait(300);
  await act(async () => calls[0].resolve(ritualFixtures.preview));
  await show(second);
  await wait(300);

  expect(latest().loading).toBe(true);
  expect(latest().preview?.text).toBe('Weekdays at 02:00');
});

test('useSchedulePreview_WhenTheAnswerIsAnError_ShouldGiveTheErrorAndNoPreview', async () => {
  await show(first);
  await wait(300);
  await act(async () => calls[0].resolve(ritualFixtures.preview));
  await show(second);
  await wait(300);
  await act(async () => calls[1].resolve(failure));

  expect(latest().error).toBe('Runs must be at least 1 hour apart.');
  expect(latest().preview).toBeNull();
  expect(latest().failed).toBe(false);
});

test('useSchedulePreview_WhenTheRequestFails_ShouldMarkItFailedKeepThePreviewAndAskAgainOnRetry', async () => {
  await show(first);
  await wait(300);
  await act(async () => calls[0].resolve(ritualFixtures.preview));
  await show(second);
  await wait(300);
  await act(async () => calls[1].reject());

  expect(latest().failed).toBe(true);
  expect(latest().error).toBeNull();

  await act(async () => latest().retry());
  await wait(300);
  expect(calls).toHaveLength(3);
  expect(calls[2].schedule).toEqual(second);
});
