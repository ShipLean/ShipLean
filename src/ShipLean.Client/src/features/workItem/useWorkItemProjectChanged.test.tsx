import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act } from 'react';
import { createRoot } from 'react-dom/client';
import { expect, test, vi } from 'vitest';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { fakeConnection } from '../../realtime/testing/fakeConnection';

const hub = fakeConnection();
vi.mock('../../realtime/connection', async (original) => ({
  ...(await original<typeof import('../../realtime/connection')>()),
  createProjectConnection: () => hub.connection,
}));
const reads = vi.hoisted(() => ({ item: 0 }));
vi.mock('@shiplean/core/api/client', async (original) => ({
  ...(await original<typeof import('@shiplean/core/api/client')>()),
  api: {
    get: vi.fn(async (path: string) => {
      if (path.includes('/work-items/')) reads.item += 1;
      return { id: 'item' };
    }),
  },
}));

const { useProjectRealtime } = await import('../../realtime/useProjectRealtime');
const { useWorkItem } = await import('./workItemApi');

const projectId = '0199a000-0000-7000-8000-000000000012';

function Screen() {
  useProjectRealtime('SHIP');
  // The page, its form and its side each read the item.
  useWorkItem(projectId, 'SHIP-1');
  useWorkItem(projectId, 'SHIP-1');
  return null;
}

test('useWorkItem_WhenTeammateChangedTheProject_ShouldReadTheItemAgainOnce', async () => {
  vi.useFakeTimers();
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false, staleTime: Infinity } },
  });
  client.setQueryData(['projects', 'by-key', 'SHIP'], { id: projectId } as ProjectDto);
  const root = createRoot(document.createElement('div'));
  act(() =>
    root.render(
      <QueryClientProvider client={client}>
        <Screen />
      </QueryClientProvider>,
    ),
  );
  await act(() => vi.advanceTimersByTimeAsync(0));
  const before = reads.item;

  hub.deliver({ type: 'projectChanged', projectId, clientId: null });
  await act(() => vi.advanceTimersByTimeAsync(0));

  expect(reads.item).toBe(before + 1);
  act(() => root.unmount());
  vi.useRealTimers();
});
