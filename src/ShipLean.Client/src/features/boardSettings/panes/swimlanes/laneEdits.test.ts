import { describe, expect, it } from 'vitest';
import type { CriteriaClause, SwimlaneJson } from '@shiplean/core/api/persisted';
import { acceptsDrops, blankLane, moveLane, withCriteria } from './laneEdits';

const lane = (id: string, clauses: CriteriaClause[] | null): SwimlaneJson => ({
  id,
  name: id,
  colour: null,
  kind: clauses === null ? 'manual' : 'criteria',
  criteria: clauses === null ? null : { match: 'all', clauses },
});
const clause = (field: string, op: CriteriaClause['op'], value: CriteriaClause['value']) => ({
  field,
  op,
  value,
});

describe('acceptsDrops', () => {
  it('is true for a manual lane and the default lane', () => {
    expect(acceptsDrops(lane('m', null), 'tokens', true)).toBe(true);
    expect(acceptsDrops({ ...lane('d', null), kind: 'default' }, 'tokens', true)).toBe(true);
  });

  it('is true when every clause is = on a droppable field', () => {
    expect(
      acceptsDrops(
        lane('a', [clause('priority', '=', 1), clause('assignee', '=', '@me')]),
        'tokens',
        true,
      ),
    ).toBe(true);
  });

  it('is true for = on the estimate and for an estimate that is empty', () => {
    expect(acceptsDrops(lane('a', [clause('estimateTokens', '=', 60_000)]), 'tokens', true)).toBe(
      true,
    );
    expect(
      acceptsDrops(lane('a', [clause('estimateTokens', 'isEmpty', null)]), 'tokens', true),
    ).toBe(true);
    expect(acceptsDrops(lane('a', [clause('estimateTokens', '>', 1)]), 'tokens', true)).toBe(false);
    expect(acceptsDrops(lane('a', [clause('priority', 'isEmpty', null)]), 'tokens', true)).toBe(
      false,
    );
  });

  it('is false for a criteria lane with no clauses', () => {
    expect(acceptsDrops(lane('a', []), 'tokens', true)).toBe(false);
    expect(acceptsDrops({ ...lane('a', []), criteria: null }, 'tokens', true)).toBe(false);
  });

  it('is false for another operator on a droppable field', () => {
    expect(acceptsDrops(lane('a', [clause('priority', '<', 2)]), 'tokens', true)).toBe(false);
  });

  it('is false for = on a field the board cannot write', () => {
    expect(
      acceptsDrops(
        lane('a', [clause('priority', '=', 1), clause('tags', '=', 'x')]),
        'tokens',
        true,
      ),
    ).toBe(false);
  });
});

describe('moveLane', () => {
  const lanes = ['a', 'b', 'c'].map((id) => lane(id, null));
  it('moves a lane to the new index', () => {
    expect(moveLane(lanes, 0, 2).map((l) => l.id)).toEqual(['b', 'c', 'a']);
  });
  it('ignores a move off either end', () => {
    expect(moveLane(lanes, 0, -1)).toBe(lanes);
    expect(moveLane(lanes, 2, 3)).toBe(lanes);
  });
});

describe('withCriteria', () => {
  it('turns an empty clause list into no criteria', () => {
    expect(
      withCriteria(lane('a', [clause('priority', '=', 1)]), { match: 'all', clauses: [] }).criteria,
    ).toBeNull();
  });
});

describe('blankLane', () => {
  it('is a manual lane with its own id', () => {
    const a = blankLane();
    expect(a.kind).toBe('manual');
    expect(a.id).not.toBe(blankLane().id);
  });
});

describe('acceptsDrops on the estimate of the other unit', () => {
  it.each([
    ['tokens', clause('points', '=', 5)],
    ['points', clause('estimateTokens', '=', 60_000)],
    ['points', clause('estimateTokens', 'isEmpty', null)],
  ] as const)('is false in %s for %o, alone or beside a droppable clause', (unit, hidden) => {
    expect(acceptsDrops(lane('a', [hidden]), unit, true)).toBe(false);
    expect(acceptsDrops(lane('a', [clause('priority', '=', 1), hidden]), unit, true)).toBe(false);
  });

  it.each([
    ['tokens', clause('estimateTokens', '=', 60_000)],
    ['points', clause('points', '=', 5)],
  ] as const)('is true in %s for %o', (unit, shown) => {
    expect(acceptsDrops(lane('a', [shown]), unit, true)).toBe(true);
  });
});

describe('acceptsDrops and sprint clauses', () => {
  const sprint = 'b1f0c6d2-0000-4000-8000-000000000024';

  it('counts a sprint-only lane as droppable only while sprints are on', () => {
    const only = lane('a', [clause('sprint', '=', sprint)]);
    expect(acceptsDrops(only, 'points', true)).toBe(true);
    expect(acceptsDrops(only, 'points', false)).toBe(false);
  });

  it('judges a mixed lane by its other clauses while sprints are off', () => {
    const mixed = lane('a', [clause('sprint', 'in', [sprint]), clause('priority', '=', 1)]);
    expect(acceptsDrops(mixed, 'points', true)).toBe(false);
    expect(acceptsDrops(mixed, 'points', false)).toBe(true);
  });
});
