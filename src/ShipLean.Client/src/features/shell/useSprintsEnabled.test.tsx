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
  vi.restoreAllMocks();
  localStorage.clear();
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

const stored = 'shiplean.sprints.SHIP';

test('UseSprintsEnabled_WhileLoadingWithSprintsRememberedOff_ShouldSayOff', async () => {
  localStorage.setItem(stored, 'off');
  expect(await sprintsEnabledFor()).toBe(false);
});

test('UseSprintsEnabled_WhileLoadingWithSprintsRememberedOn_ShouldSayOn', async () => {
  localStorage.setItem(stored, 'on');
  expect(await sprintsEnabledFor()).toBe(true);
});

test('UseSprintsEnabled_WhenListDiffersFromMemory_ShouldFollowTheListAndRememberIt', async () => {
  localStorage.setItem(stored, 'off');
  expect(await sprintsEnabledFor(true)).toBe(true);
  expect(localStorage.getItem(stored)).toBe('on');
  expect(await sprintsEnabledFor(false)).toBe(false);
  expect(localStorage.getItem(stored)).toBe('off');
});

test('UseSprintsEnabled_WhenStorageHoldsJunk_ShouldSayOn', async () => {
  localStorage.setItem(stored, '{"off":');
  expect(await sprintsEnabledFor()).toBe(true);
});

test('UseSprintsEnabled_WhenStorageIsBlocked_ShouldStillAnswer', async () => {
  const blocked = () => {
    throw new DOMException('blocked', 'SecurityError');
  };
  const read = vi.spyOn(Storage.prototype, 'getItem').mockImplementation(blocked);
  const write = vi.spyOn(Storage.prototype, 'setItem').mockImplementation(blocked);
  expect(await sprintsEnabledFor()).toBe(true);
  expect(await sprintsEnabledFor(false)).toBe(false);
  expect(read).toHaveBeenCalled();
  expect(write).toHaveBeenCalled();
});
