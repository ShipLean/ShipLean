import { QueryClient, QueryClientProvider, useQuery } from '@tanstack/react-query';
import { act } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { fakeConnection } from '../../../realtime/testing/fakeConnection';

const hub = fakeConnection();
vi.mock('../../../realtime/connection', async (original) => ({
  ...(await original<typeof import('../../../realtime/connection')>()),
  createProjectConnection: () => hub.connection,
}));
// `tokens` is what a token project's item carries; a points project's item has none. `comments` hangs off the item's key.
const reads = vi.hoisted(() => ({ count: 0, comments: 0, tokens: {} as object | null }));
vi.mock('@shiplean/core/api/client', async (original) => ({
  ...(await original<typeof import('@shiplean/core/api/client')>()),
  api: {
    get: vi.fn(async () => {
      reads.count += 1;
      return { id: 'parent', tokens: reads.tokens, children: [{ id: 'child' }] };
    }),
  },
}));

const { useProjectRealtime } = await import('../../../realtime/useProjectRealtime');
const { useWorkItem, workItemCommentsKey } = await import('../workItemApi');
const { useChildEvents } = await import('./useChildEvents');

const projectId = '0199a000-0000-7000-8000-000000000012';

function Screen() {
  useProjectRealtime('SHIP');
  const item = useWorkItem(projectId, 'SHIP-1').data;
  useChildEvents(projectId, 'SHIP-1', item);
  useQuery({
    queryKey: workItemCommentsKey(projectId, 'SHIP-1'),
    queryFn: () => (reads.comments += 1),
  });
  return null;
}

let root: Root;
async function open() {
  vi.useFakeTimers();
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  reads.count = 0;
  reads.comments = 0;
  const queryClient = new QueryClient({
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
}
beforeEach(() => {
  reads.tokens = {};
  return open();
});
function close() {
  act(() => root.unmount());
  vi.useRealTimers();
}
afterEach(close);

// Delivers one event from a teammate (no clientId) and says whether the item was read again.
async function refetched(event: Record<string, unknown>) {
  const before = reads.count;
  hub.deliver({ projectId, clientId: null, ...event });
  await act(() => vi.advanceTimersByTimeAsync(0));
  return reads.count > before;
}

// In a token project a row shows the sum under its child, so a change one level down is read too. A state move or a new
// estimate names no parent, so any item's is read.
const summedEvents = [
  { type: 'workItemCreated', id: 'new', key: 'SHIP-9', workItemType: 'task', parentId: 'child' },
  { type: 'workItemRemoved', id: 'gone', parentId: 'child' },
  { type: 'workItemMoved', id: 'other', parentId: 'child' },
  { type: 'workItemUpdated', id: 'other', revision: 2, fields: ['state'], pulled: false },
  { type: 'workItemUpdated', id: 'other', revision: 2, fields: ['estimateTokens'], pulled: false },
];

test.each(summedEvents)(
  'useChildEvents_WhenTokenProject_ShouldReadOnlyTheItemAgain: $type $fields',
  async (event) => {
    // Counted from here: joining the project reads everything once.
    const comments = reads.comments;

    expect(await refetched(event)).toBe(true);
    expect(reads.comments).toBe(comments);
  },
);

test.each(summedEvents)(
  'useChildEvents_WhenPointsProject_ShouldIgnore: $type $fields',
  async (event) => {
    close();
    reads.tokens = null;
    await open();

    expect(await refetched(event)).toBe(false);
  },
);
