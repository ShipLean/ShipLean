import { expect, test } from 'vitest';
import type { BoardTypeStatesDto } from '@shiplean/core/api/boards';
import type { TransitionJson } from '@shiplean/core/api/persisted';
import {
  fromsOf,
  invalidReason,
  refusalFor,
  removedFromNote,
  transitionLabel,
  written,
} from './transitionEdits';

const ref = (name: string) => ({ stateId: name.toLowerCase(), name });
const states: BoardTypeStatesDto[] = [
  {
    type: 'story',
    states: ['New', 'Idea', 'Active'].map((name) => ({
      ...ref(name),
      id: name.toLowerCase(),
      category: 'proposed',
    })),
  },
];
const of = (froms: string[], to = 'Active', id = 't1'): TransitionJson => ({
  id,
  type: 'story',
  from: froms.length === 0 ? null : ref(froms[0]),
  froms: froms.map(ref),
  to: ref(to),
  actions: [],
});
const old = (from: string | null): TransitionJson => ({
  ...of(from === null ? [] : [from]),
  froms: undefined,
});

test('fromsOf_WhenTheDocumentHasNoFroms_ShouldReadFrom', () => {
  expect(fromsOf(old('New'))).toEqual([ref('New')]);
  expect(fromsOf(old(null))).toEqual([]);
});

test('written_WhenTheDocumentHasNoFroms_ShouldAddThem', () => {
  expect(written(old('New')).froms).toEqual([ref('New')]);
  expect(written(old(null))).toMatchObject({ from: null, froms: [] });
});

test('invalidReason_WhenOneFromIsLive_ShouldBeNull', () => {
  expect(invalidReason(of(['New', 'Gone']), states)).toBeNull();
});

test('invalidReason_WhenEveryFromOrToIsGone_ShouldNameThem', () => {
  expect(invalidReason(of(['Gone', 'Lost']), states)).toBe('Gone and Lost were removed');
  expect(invalidReason(of(['New'], 'Gone'), states)).toBe('Gone was removed');
});

test('removedFromNote_WhenSomeFromsAreGone_ShouldNameTheOthers', () => {
  expect(removedFromNote(of(['New', 'Gone', 'Idea']), states)).toBe(
    'Gone was removed. It still fires from New and Idea.',
  );
  expect(removedFromNote(of(['New']), states)).toBeNull();
  expect(removedFromNote(of(['Gone']), states)).toBeNull();
});

test('transitionLabel_WhenSeveralFroms_ShouldListThem', () => {
  expect(transitionLabel(of(['New', 'Idea']))).toBe('Story · New, Idea → Active');
  expect(transitionLabel(of([]))).toBe('Story · Any state → Active');
});

test('refusalFor_WhenAFromIsTaken_ShouldNameIt', () => {
  const taken = [of(['New', 'Idea'])];
  expect(refusalFor(taken, 'story', [ref('Idea')], ref('Active'))).toBe(
    'Idea → Active is already in another transition.',
  );
});

test('refusalFor_WhenNothingClashes_ShouldBeNull', () => {
  const taken = [of(['New'])];
  expect(refusalFor(taken, 'story', [], ref('Active'))).toBeNull();
  expect(refusalFor(taken, 'bug', [ref('New')], ref('Active'))).toBeNull();
  expect(refusalFor(taken, 'story', [ref('New')], ref('Idea'))).toBeNull();
  expect(refusalFor(taken, 'story', [ref('New')], ref('Active'), 't1')).toBeNull();
});

test('refusalFor_WhenBothAreAnyState_ShouldRefuse', () => {
  expect(refusalFor([old(null)], 'story', [], ref('Active'))).toBe(
    'Any state → Active is already in another transition.',
  );
});
