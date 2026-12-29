import { afterEach, expect, test, vi } from 'vitest';
import { saveToursSeen, withSeen } from './toursApi';
import type { TourDefinition } from './types';

const tour: TourDefinition = { id: 'board', version: 2, screen: 'storiesBoard', steps: [] };

afterEach(() => vi.unstubAllGlobals());

test('withSeen_WhenTourUnseen_ShouldAddItAndKeepTheOthers', () => {
  const seen = { backlog: 4 };

  expect(withSeen(seen, tour)).toEqual({ backlog: 4, board: 2 });
  expect(seen).toEqual({ backlog: 4 });
});

test('withSeen_WhenTourSeenAtAnOlderVersion_ShouldOverwriteOnlyIt', () => {
  expect(withSeen({ backlog: 4, board: 1 }, tour)).toEqual({ backlog: 4, board: 2 });
});

test('saveToursSeen_ShouldPutTheWholeMapAsTheToursPreference', async () => {
  const fetchStub = vi.fn().mockResolvedValue(new Response(null, { status: 204 }));
  vi.stubGlobal('fetch', fetchStub);

  await saveToursSeen({ board: 2 });

  const [url, init] = fetchStub.mock.calls[0] as [string, RequestInit];
  expect(url).toContain('/api/me/preferences/tours');
  expect(init.method).toBe('PUT');
  expect(JSON.parse(init.body as string)).toEqual({ board: 2 });
});
