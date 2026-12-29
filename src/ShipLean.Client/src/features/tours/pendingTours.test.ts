import { expect, test } from 'vitest';
import { pendingTours } from './pendingTours';
import type { TourDefinition } from './types';

const tour = (
  id: string,
  version = 1,
  screen: TourDefinition['screen'] = 'storiesBacklog',
): TourDefinition => ({ id, version, screen, steps: [{ target: null, title: id, body: id }] });

const registry = [tour('second'), tour('first'), tour('elsewhere', 1, 'sprints')];
const ids = (found: TourDefinition[]) => found.map((t) => t.id);

test('pendingTours_WhenDisabled_ShouldReturnNone', () => {
  expect(pendingTours(registry, 'storiesBacklog', { enabled: false, seen: {} })).toEqual([]);
});

test('pendingTours_WhenUnseen_ShouldReturnInRegistryOrder', () => {
  const found = pendingTours(registry, 'storiesBacklog', { enabled: true, seen: {} });

  expect(ids(found)).toEqual(['second', 'first']);
});

test('pendingTours_WhenSeenSameVersion_ShouldSkip', () => {
  const found = pendingTours(registry, 'storiesBacklog', { enabled: true, seen: { second: 1 } });

  expect(ids(found)).toEqual(['first']);
});

test('pendingTours_WhenVersionBumped_ShouldReturnIt', () => {
  const found = pendingTours([tour('bumped', 3)], 'storiesBacklog', {
    enabled: true,
    seen: { bumped: 2 },
  });

  expect(ids(found)).toEqual(['bumped']);
});

test('pendingTours_WhenOtherScreen_ShouldSkip', () => {
  const found = pendingTours(registry, 'sprints', { enabled: true, seen: {} });

  expect(ids(found)).toEqual(['elsewhere']);
});
