import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, useEffect } from 'react';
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
    post: vi.fn(async () => undefined),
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

const { useProjectRealtime } = await import('../../realtime/useProjectRealtime');
const { useAgentPanel } = await import('./agentPanelApi');
const { boardRootKey } = await import('../board/boardApi');
const { backlogRootKey } = await import('../../queries/backlogKeys');
const { taskboardKey } = await import('../taskboard/taskboardApi');
const { workItemKey } = await import('../workItem/workItemApi');

const projectId = '0199a000-0000-7000-8000-000000000012';

let panel: ReturnType<typeof useAgentPanel>;
let queryClient: QueryClient;

function Screen() {
  useProjectRealtime('SHIP');
  const result = useAgentPanel(projectId, 'SHIP-1');
  useEffect(() => {
    panel = result;
  });
  return null;
}

let root: Root;
beforeEach(async () => {
  vi.useFakeTimers();
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  reads.count = 0;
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

async function readsOnLock(workItemId: string) {
  const before = reads.count;
  hub.deliver({
    type: 'stateLockChanged',
    projectId,
    clientId: null,
    workItemId,
    locked: false,
  });
  await act(() => vi.advanceTimersByTimeAsync(0));
  return reads.count - before;
}

test('agentPanelApi_WhenStateLockChanged_ShouldRefetchOnce', async () => {
  expect(await readsOnLock('item')).toBe(1);
});

test('agentPanelApi_WhenStateLockChangedOnAnotherItem_ShouldNotRead', async () => {
  expect(await readsOnLock('other')).toBe(0);
});

test('agentPanelApi_WhenStopped_ShouldReadTheItemAndTheScreensBehindItAgain', async () => {
  const keys = [
    workItemKey(projectId, 'SHIP-2'),
    boardRootKey(projectId, 'b1'),
    backlogRootKey(projectId),
    taskboardKey(projectId, { kind: 'sprint', sprintId: 's1' }),
  ];
  for (const key of keys) queryClient.setQueryData(key, {});

  act(() => panel.stop.mutate());
  await act(() => vi.advanceTimersByTimeAsync(0));

  expect(keys.map((key) => queryClient.getQueryState(key)?.isInvalidated)).toEqual(
    keys.map(() => true),
  );
});
