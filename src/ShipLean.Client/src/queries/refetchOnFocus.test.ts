import { QueryClient } from '@tanstack/react-query';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { realtime } from '../realtime/realtime';
import { FOCUS_FRESH_MS, refetchOnFocus } from './refetchOnFocus';
import { meKey, projectByKeyKey, projectsKey, projectSprintsKey } from './shared';

const sprints = projectSprintsKey('p1');
let client: QueryClient;

beforeEach(() => {
  vi.useFakeTimers();
  // Kept past FOCUS_FRESH_MS: nothing observes these queries, so the default gcTime would drop them.
  client = new QueryClient({ defaultOptions: { queries: { gcTime: Infinity } } });
  realtime.connectionState.set('live');
});
afterEach(() => {
  client.clear();
  realtime.connectionState.set('connecting');
  vi.useRealTimers();
});

function onFocus(queryKey: readonly unknown[]): boolean {
  return refetchOnFocus(client.getQueryCache().find({ queryKey })!);
}

test('refetchOnFocus_WhenLiveAndProjectDataIsRecent_ShouldNotRefetch', () => {
  client.setQueryData(sprints, []);
  vi.advanceTimersByTime(FOCUS_FRESH_MS - 1);
  expect(onFocus(sprints)).toBe(false);
});

test('refetchOnFocus_WhenLiveAndProjectDataIsOld_ShouldRefetch', () => {
  client.setQueryData(sprints, []);
  vi.advanceTimersByTime(FOCUS_FRESH_MS);
  expect(onFocus(sprints)).toBe(true);
});

test('refetchOnFocus_WhenProjectDataIsInvalidated_ShouldRefetch', async () => {
  client.setQueryData(sprints, []);
  await client.invalidateQueries({ queryKey: sprints });
  expect(onFocus(sprints)).toBe(true);
});

test.each(['connecting', 'reconnecting', 'offline'] as const)(
  'refetchOnFocus_WhenTheHubIsNotLive_ShouldRefetch (%s)',
  (state) => {
    realtime.connectionState.set(state);
    client.setQueryData(sprints, []);
    expect(onFocus(sprints)).toBe(true);
  },
);

test.each([[meKey], [projectsKey], [projectByKeyKey('SHIP')]])(
  'refetchOnFocus_WhenNotProjectData_ShouldRefetch (%j)',
  (queryKey) => {
    client.setQueryData(queryKey, {});
    expect(onFocus(queryKey)).toBe(true);
  },
);
