import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { fakeConnection } from '../../realtime/testing/fakeConnection';

const hub = fakeConnection();
vi.mock('../../realtime/connection', async (original) => ({
  ...(await original<typeof import('../../realtime/connection')>()),
  createProjectConnection: () => hub.connection,
}));
const reads = vi.hoisted(() => ({ count: 0 }));
vi.mock('@shiplean/core/api/client', async (original) => ({
  ...(await original<typeof import('@shiplean/core/api/client')>()),
  api: {
    get: vi.fn(async (url: string) => {
      if (!url.endsWith('/agent-sessions')) return { id: 'item' };
      reads.count += 1;
      return {
        visible: false,
        availability: { canStart: false, reason: 'noConnection', message: '' },
        sessions: [],
      };
    }),
  },
}));

// The item's id without the item's own reads: that hook also reads the whole item's key again on a lock change, which would
// hide whether the panel listens itself.
vi.mock('../workItem/workItemApi', async (original) => ({
  ...(await original<typeof import('../workItem/workItemApi')>()),
  useWorkItem: () => ({ data: { id: 'item' } }),
}));

const { useProjectRealtime } = await import('../../realtime/useProjectRealtime');
const { useAgentPanel } = await import('./agentPanelApi');

const projectId = '0199a000-0000-7000-8000-000000000012';

function Screen() {
  useProjectRealtime('SHIP');
  useAgentPanel(projectId, 'SHIP-1');
  return null;
}

let root: Root;
beforeEach(async () => {
  vi.useFakeTimers();
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  reads.count = 0;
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
});
afterEach(() => {
  act(() => root.unmount());
  vi.useRealTimers();
});

async function refetched(workItemId: string) {
  const before = reads.count;
  hub.deliver({
    type: 'agentSessionChanged',
    projectId,
    clientId: null,
    workItemId,
    sessionId: 's1',
  });
  await act(() => vi.advanceTimersByTimeAsync(0));
  return reads.count > before;
}

test('useAgentPanel_WhenAnAgentSessionChangedOnTheItem_ShouldReadThePanelAgain', async () => {
  expect(await refetched('item')).toBe(true);
});

test('useAgentPanel_WhenAnAgentSessionChangedOnAnotherItem_ShouldNotRead', async () => {
  expect(await refetched('other')).toBe(false);
});

async function refetchedOnLock(workItemId: string) {
  const before = reads.count;
  hub.deliver({
    type: 'stateLockChanged',
    projectId,
    clientId: null,
    workItemId,
    locked: false,
  });
  await act(() => vi.advanceTimersByTimeAsync(0));
  return reads.count > before;
}

test('agentPanelApi_WhenStateLockChanged_ShouldRefetch', async () => {
  expect(await refetchedOnLock('item')).toBe(true);
});

test('agentPanelApi_WhenStateLockChangedOnAnotherItem_ShouldNotRead', async () => {
  expect(await refetchedOnLock('other')).toBe(false);
});
