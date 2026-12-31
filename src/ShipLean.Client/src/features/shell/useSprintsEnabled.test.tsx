import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act } from 'react';
import { createRoot } from 'react-dom/client';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { afterEach, expect, test, vi } from 'vitest';
import type { ProjectSummaryDto } from '@shiplean/core/api/projects';
import { projectsKey } from '../../queries/shared';
import { recentProjectsKey } from './shellApi';
import { useSprintsEnabled } from './useSprintsEnabled';

// The answer on /p/SHIP, with the project list already in the cache, or still loading when no setting is given.
async function sprintsEnabledFor(sprintsEnabled?: boolean) {
  const client = new QueryClient({ defaultOptions: { queries: { staleTime: Infinity } } });
  if (sprintsEnabled === undefined) {
    // A request that never answers keeps the list loading.
    vi.stubGlobal('fetch', () => new Promise<Response>(() => {}));
  } else {
    client.setQueryData(projectsKey, [
      { id: 'p1', key: 'SHIP', sprintsEnabled } as ProjectSummaryDto,
    ]);
  }
  client.setQueryData(recentProjectsKey, []);
  let answer: boolean | undefined;
  function Probe() {
    answer = useSprintsEnabled();
    return null;
  }
  await act(async () => {
    createRoot(document.createElement('div')).render(
      <QueryClientProvider client={client}>
        <MemoryRouter initialEntries={['/p/SHIP']}>
          <Routes>
            <Route path="/p/:key" element={<Probe />} />
          </Routes>
        </MemoryRouter>
      </QueryClientProvider>,
    );
  });
  return answer;
}

afterEach(() => {
  vi.unstubAllGlobals();
});

test('UseSprintsEnabled_WhileProjectIsLoading_ShouldSayOn', async () => {
  expect(await sprintsEnabledFor()).toBe(true);
});

test('UseSprintsEnabled_WhenProjectHasSprintsOff_ShouldSayOff', async () => {
  expect(await sprintsEnabledFor(false)).toBe(false);
});

test('UseSprintsEnabled_WhenProjectHasSprintsOn_ShouldSayOn', async () => {
  expect(await sprintsEnabledFor(true)).toBe(true);
});
