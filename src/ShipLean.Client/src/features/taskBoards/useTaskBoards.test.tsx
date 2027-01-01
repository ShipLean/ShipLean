import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act } from 'react';
import { createRoot } from 'react-dom/client';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';

const events = new Map<string, () => void>();
vi.mock('../../realtime', () => ({
  registerInvalidation: (type: string, handler: () => void) => {
    events.set(type, handler);
    return () => events.delete(type);
  },
}));
// Each read stays open until the test answers it.
const reads: (() => void)[] = [];
vi.mock('@shiplean/core/api/taskBoards', () => ({
  taskBoardsKeys: { list: (projectId: string) => ['projects', projectId, 'task-boards'] },
  getTaskBoards: () => new Promise((resolve) => reads.push(() => resolve({}))),
}));

const { useTaskBoards } = await import('./useTaskBoards');

function Screen() {
  useTaskBoards('p1');
  return null;
}

const root = () => createRoot(document.createElement('div'));
let shown: ReturnType<typeof root>;

const run = (change: () => void) =>
  act(async () => {
    change();
    await vi.advanceTimersByTimeAsync(0);
  });
const answer = () => run(() => reads.at(-1)?.());

beforeEach(async () => {
  vi.useFakeTimers();
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  reads.length = 0;
  shown = root();
  await run(() =>
    shown.render(
      <QueryClientProvider client={new QueryClient()}>
        <Screen />
      </QueryClientProvider>,
    ),
  );
  await answer();
});
afterEach(() => {
  act(() => shown.unmount());
  vi.useRealTimers();
});

test.each([
  'workItemCreated',
  'workItemUpdated',
  'workItemMoved',
  'workItemReordered',
  'workItemRemoved',
  'statesChanged',
  'projectChanged',
])('TaskBoards_When%sArrives_ShouldReadTheListAgain', async (type) => {
  await run(() => events.get(type)?.());

  expect(reads).toHaveLength(2);
});

test('TaskBoards_WhenABurstOfEventsArrives_ShouldReadNoMoreThanTwice', async () => {
  await run(() => {
    for (let i = 0; i < 20; i++) events.get('workItemMoved')?.();
  });
  expect(reads).toHaveLength(2);
  await answer();
  await answer();

  // The one in flight, then the one queued behind it: the first read is the page's own.
  expect(reads).toHaveLength(3);
});
