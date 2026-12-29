import { expect, test } from 'vitest';
import { routeIds } from '../../routes';
import { shellTestIds } from '../shell/testIds';
import { tours } from './registry';
import type { TourDefinition } from './types';

// Every value of every testIds.ts: what a step may target.
const modules = import.meta.glob<Record<string, Record<string, string>>>('/src/**/testIds.ts', {
  eager: true,
});
const knownTestIds = new Set(
  Object.values(modules).flatMap((module) => Object.values(module).flatMap(Object.values)),
);

const kebab = /^[a-z0-9]+(-[a-z0-9]+)*$/;

function registryProblems(
  registry: readonly TourDefinition[],
  known: ReadonlySet<string>,
): string[] {
  const problems: string[] = [];
  const seen = new Set<string>();
  for (const { id, version, screen, steps } of registry) {
    if (seen.has(id)) problems.push(`${id}: duplicate id`);
    seen.add(id);
    if (!kebab.test(id)) problems.push(`${id}: id is not kebab case`);
    // The server refuses a longer one (TourSeenRules), so its save would always fail.
    if (id.length > 64) problems.push(`${id}: id is over 64 characters`);
    if (!Number.isInteger(version) || version < 1)
      problems.push(`${id}: version ${version} is not a whole number from 1`);
    if (steps.length === 0) problems.push(`${id}: no steps`);
    if (!routeIds.includes(screen)) problems.push(`${id}: unknown screen ${screen}`);
    for (const { target } of steps) {
      if (target !== null && !known.has(target))
        problems.push(`${id}: target ${target} is not a test id`);
    }
  }
  return problems;
}

const good: TourDefinition = {
  id: 'good-tour-2',
  version: 1,
  screen: 'storiesBacklog',
  steps: [
    { target: shellTestIds.userButton, title: 'You', body: 'Your menu.' },
    { target: null, title: 'Done', body: 'That is all.' },
  ],
};
const problemsOf = (...registry: TourDefinition[]) => registryProblems(registry, knownTestIds);

test('knownTestIds_ShouldHoldTheShellsIds', () => {
  expect(Object.keys(modules)).toContain('/src/features/shell/testIds.ts');
  expect(knownTestIds).toContain(shellTestIds.userButton);
});

test('registryProblems_WhenTourIsSound_ShouldFindNone', () => {
  expect(problemsOf(good)).toEqual([]);
});

test('registryProblems_WhenIdRepeats_ShouldReportIt', () => {
  expect(problemsOf(good, good)).toEqual(['good-tour-2: duplicate id']);
});

test.each(['Board', 'board_tour', 'board--tour', '-board', 'board-', ''])(
  'registryProblems_WhenIdIsNotKebab_ShouldReportIt %j',
  (id) => {
    expect(problemsOf({ ...good, id })).toEqual([`${id}: id is not kebab case`]);
  },
);

test('registryProblems_WhenIdIs64Characters_ShouldFindNone', () => {
  expect(problemsOf({ ...good, id: 'a'.repeat(64) })).toEqual([]);
});

test('registryProblems_WhenIdIsOver64Characters_ShouldReportIt', () => {
  const id = 'a'.repeat(65);

  expect(problemsOf({ ...good, id })).toEqual([`${id}: id is over 64 characters`]);
});

test.each([0, -1, 1.5, Number.NaN])(
  'registryProblems_WhenVersionIsNotAWholeNumberFromOne_ShouldReportIt %d',
  (version) => {
    expect(problemsOf({ ...good, version })).toEqual([
      `good-tour-2: version ${version} is not a whole number from 1`,
    ]);
  },
);

test('registryProblems_WhenNoSteps_ShouldReportIt', () => {
  expect(problemsOf({ ...good, steps: [] })).toEqual(['good-tour-2: no steps']);
});

test('registryProblems_WhenScreenIsUnknown_ShouldReportIt', () => {
  const screen = 'nowhere' as TourDefinition['screen'];

  expect(problemsOf({ ...good, screen })).toEqual(['good-tour-2: unknown screen nowhere']);
});

test('registryProblems_WhenTargetIsNotATestId_ShouldReportIt', () => {
  const steps = [{ target: '.card', title: 'Card', body: 'A card.' }];

  expect(problemsOf({ ...good, steps })).toEqual(['good-tour-2: target .card is not a test id']);
});

test('tours_ShouldHaveNoProblems', () => {
  expect(registryProblems(tours, knownTestIds)).toEqual([]);
});
