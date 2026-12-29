import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { fakeConnection } from '../../realtime/testing/fakeConnection';
import { ritualFixtures } from './fixtures';

const hub = fakeConnection();
vi.mock('../../realtime/connection', async (original) => ({
  ...(await original<typeof import('../../realtime/connection')>()),
  createProjectConnection: () => hub.connection,
}));

const reads = vi.hoisted(() => ({
  urls: [] as string[],
  held: undefined as Promise<void> | undefined,
}));
vi.mock('@shiplean/core/api/client', async (original) => ({
  ...(await original<typeof import('@shiplean/core/api/client')>()),
  api: {
    get: vi.fn(async (url: string) => {
      reads.urls.push(url);
      const read = reads.urls.length;
      await reads.held;
      return { read };
    }),
  },
}));

const { useProjectRealtime } = await import('../../realtime/useProjectRealtime');
const { ritualKeys, useRitual, useRitualMark, useRitualRun, useRitualRuns, useRituals } =
  await import('./ritualQueries');

const projectId = '0199a000-0000-7000-8000-000000000012';
const ritualId = ritualFixtures.ritual.id;
const otherRitualId = ritualFixtures.list.rituals[2].id;
const runId = ritualFixtures.run.run.id;
const base = `/api/projects/${projectId}/rituals`;

function Screen() {
  useProjectRealtime('SHIP');
  useRituals(projectId);
  useRitualMark(projectId);
  useRitual(projectId, ritualId);
  useRitual(projectId, otherRitualId);
  useRitualRuns(projectId, ritualId);
  useRitualRun(projectId, ritualId, runId);
  return null;
}

let root: Root;
let queryClient: QueryClient;
beforeEach(async () => {
  vi.useFakeTimers();
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  reads.urls = [];
  reads.held = undefined;
  queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false, staleTime: Infinity } },
  });
  queryClient.setQueryData(['projects', 'by-key', 'SHIP'], { id: projectId } as ProjectDto);
  root = createRoot(document.createElement('div'));
  act(() => {
    root.render(
      <QueryClientProvider client={queryClient}>
        <Screen />
      </QueryClientProvider>,
    );
  });
  await act(() => vi.advanceTimersByTimeAsync(0));
});
afterEach(() => {
  act(() => root.unmount());
  vi.useRealTimers();
});

const countOf = (url: string) => reads.urls.filter((read) => read === url).length;

async function deliverChange(changed: string) {
  reads.urls = [];
  hub.deliver({ type: 'ritualChanged', projectId, clientId: null, ritualId: changed });
  await act(() => vi.advanceTimersByTimeAsync(0));
}

test('useRituals_WhenARitualChanged_ShouldReadTheListTheMarkAndThatRitualOnce', async () => {
  await deliverChange(ritualId);

  expect(countOf(base)).toBe(1);
  expect(countOf(`${base}/mark`)).toBe(1);
  expect(countOf(`${base}/${ritualId}`)).toBe(1);
});

test('useRitual_WhenAnotherRitualChanged_ShouldNotReadThisOne', async () => {
  await deliverChange(ritualId);

  expect(countOf(`${base}/${otherRitualId}`)).toBe(0);
  expect(countOf(`${base}/${otherRitualId}/runs`)).toBe(0);
});

test('useRitualRun_WhenTheListAndTheRitualAreInvalidated_ShouldNotReadTheRun', async () => {
  reads.urls = [];
  await act(async () => {
    await queryClient.invalidateQueries({ queryKey: ritualKeys.list(projectId) });
    await queryClient.invalidateQueries({ queryKey: ritualKeys.one(projectId, ritualId) });
  });

  expect(countOf(`${base}/${ritualId}/runs/${runId}`)).toBe(0);
  expect(countOf(`${base}/${ritualId}/runs`)).toBe(0);
});

test('useRitualRun_WhenItsRitualChanged_ShouldReadTheRunAndTheRunsOnce', async () => {
  await deliverChange(ritualId);

  expect(countOf(`${base}/${ritualId}/runs/${runId}`)).toBe(1);
  expect(countOf(`${base}/${ritualId}/runs`)).toBe(1);
});

test('useRitualRun_WhenItsRitualChangedDuringTheFirstRead_ShouldReadTheRunAgain', async () => {
  const runKey = ritualKeys.run(projectId, ritualId, runId);
  let release = () => {};
  reads.held = new Promise((resolve) => (release = resolve));
  // Back to no data, with the first read on its way.
  act(() => void queryClient.resetQueries({ queryKey: runKey }));
  await act(() => vi.advanceTimersByTimeAsync(0));
  expect(queryClient.getQueryState(runKey)).toMatchObject({
    data: undefined,
    fetchStatus: 'fetching',
  });

  await deliverChange(ritualId);
  expect(countOf(`${base}/${ritualId}/runs/${runId}`)).toBe(1);

  release();
  await act(() => vi.advanceTimersByTimeAsync(0));
  expect(queryClient.getQueryState(runKey)).toMatchObject({
    status: 'success',
    fetchStatus: 'idle',
  });
});
