import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act } from 'react';
import { createRoot } from 'react-dom/client';
import { expect, test, vi } from 'vitest';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { fakeConnection } from './testing/fakeConnection';

const hub = fakeConnection();
vi.mock('./connection', async (original) => ({
  ...(await original<typeof import('./connection')>()),
  createProjectConnection: () => hub.connection,
}));
vi.mock('@shiplean/core/api/client', async (original) => ({
  ...(await original<typeof import('@shiplean/core/api/client')>()),
  api: { get: vi.fn(async () => ({})) },
}));

const { useProjectRealtime } = await import('./useProjectRealtime');

const projectId = '0199a000-0000-7000-8000-000000000012';

function Screen() {
  useProjectRealtime('SHIP');
  return null;
}

test('useProjectRealtime_WhenTeammateChangedTheProject_ShouldReadTheListAndTheKeyAgain', async () => {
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
  client.setQueryData(['projects'], []);
  client.setQueryData(['projects', projectId, 'board'], {});
  const stale = (key: string[]) => client.getQueryState(key)?.isInvalidated;
  const byKey = vi.spyOn(client, 'invalidateQueries');

  hub.deliver({ type: 'projectChanged', projectId, clientId: null });
  await act(() => vi.advanceTimersByTimeAsync(0));

  expect(stale(['projects'])).toBe(true);
  expect(byKey).toHaveBeenCalledWith({ queryKey: ['projects', 'by-key', 'SHIP'] });
  // The boards read their own on their events, which wait for a move still on its way.
  expect(stale(['projects', projectId, 'board'])).toBe(false);
  act(() => root.unmount());
  vi.useRealTimers();
});
