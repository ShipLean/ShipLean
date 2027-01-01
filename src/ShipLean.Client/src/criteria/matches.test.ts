import { describe, expect, test } from 'vitest';
import caseFile from '../../../ShipLean.TestSupport/Contracts/Criteria/criteria-contract-cases.json';
import type { CriteriaJson } from '@shiplean/core/api/persisted';
import { CRITERIA_FIELDS } from './fieldDefinition';
import type { CardDto } from '@shiplean/core/api/views';
import { fieldValuesOf, matches, ruleMatches } from './matches';
import { checkCriteria } from './validate';

interface Case {
  name: string;
  criteria: unknown;
  item: Record<string, unknown>;
  valid: boolean;
  matches: boolean | null;
  sprintsOn?: boolean;
  ruleMatches?: boolean;
}

const cases = caseFile.cases as Case[];
const asCriteria = (c: Case) => c.criteria as CriteriaJson;

describe('criteria case file', () => {
  test.each(cases.filter((c) => c.valid).map((c) => [c.name, c] as const))(
    'matches: %s',
    (_name, c) => {
      expect(checkCriteria(asCriteria(c))).toEqual([]);
      expect(matches(asCriteria(c), c.item, caseFile.me, c.sprintsOn)).toBe(c.matches);
    },
  );

  test.each(cases.filter((c) => c.ruleMatches !== undefined).map((c) => [c.name, c] as const))(
    'matches as a rule: %s',
    (_name, c) => {
      expect(ruleMatches(asCriteria(c), c.item, caseFile.me, c.sprintsOn)).toBe(c.ruleMatches);
    },
  );

  test.each(cases.filter((c) => !c.valid).map((c) => [c.name, c] as const))(
    'invalid: %s',
    (_name, c) => {
      expect(checkCriteria(asCriteria(c))).toHaveLength(1);
    },
  );
});

test('matches_WhenMeIsAnotherUser_ShouldNotMatchTheCaseFileUser', () => {
  const criteria: CriteriaJson = {
    match: 'all',
    clauses: [{ field: 'assignee', op: '=', value: '@me' }],
  };

  expect(matches(criteria, { assignee: caseFile.me }, caseFile.me)).toBe(true);
  expect(matches(criteria, { assignee: caseFile.me }, '00000001-0000-4000-8000-000000000002')).toBe(
    false,
  );
});

test('CRITERIA_FIELDS_ShouldListOnlyFieldsUsableInCriteria', () => {
  expect(CRITERIA_FIELDS).not.toContain('description');
  expect(CRITERIA_FIELDS).toContain('stateCategory');
});

const OTHER = '00000001-0000-4000-8000-000000000002';

test.each([
  ['type', 'bug', 'Bug'],
  ['stateCategory', 'inProgress', 'inprogress'],
])('matches_WhenAnExactFieldDiffersInCase_ShouldNotMatch: %s', (field, wanted, actual) => {
  const criteria: CriteriaJson = { match: 'all', clauses: [{ field, op: '=', value: wanted }] };

  expect(matches(criteria, { [field]: wanted }, OTHER)).toBe(true);
  expect(matches(criteria, { [field]: actual }, OTHER)).toBe(false);
});

test('matches_WhenGuidsDifferInHexCase_ShouldMatch', () => {
  const id = '0199f000-0000-7000-8000-000000000001';
  const criteria: CriteriaJson = {
    match: 'all',
    clauses: [{ field: 'assignee', op: '=', value: id }],
  };

  expect(matches(criteria, { assignee: id.toUpperCase() }, OTHER)).toBe(true);
});

function card(parentType: 'epic' | 'feature' | null): CardDto {
  return {
    id: 'c',
    key: 'SHIP-1',
    type: { id: 'story', name: 'Story' },
    title: 't',
    state: { id: 's', name: 'New', category: 'proposed' },
    assignee: null,
    points: null,
    childPoints: null,
    sumWarn: false,
    parent: parentType && {
      id: 'p',
      key: 'SHIP-2',
      title: 'p',
      type: { id: parentType, name: parentType },
    },
    tags: [],
    rollups: [],
    offerDone: false,
    styleRuleId: null,
    extraFields: [],
    revision: 1,
    health: null,
  } as CardDto;
}

describe('fieldValuesOf epic', () => {
  test('is the parent when the parent is an epic', () => {
    expect(fieldValuesOf(card('epic'))).toMatchObject({ epic: 'p' });
  });

  test.each([['feature' as const], [null]])(
    'is absent, not null, when the parent is %s',
    (parentType) => {
      expect('epic' in fieldValuesOf(card(parentType))).toBe(false);
    },
  );
});

describe('fieldValuesOf estimate', () => {
  const over = (value: number): CriteriaJson => ({
    match: 'all',
    clauses: [{ field: 'estimateTokens', op: '>', value }],
  });
  const none: CriteriaJson = {
    match: 'all',
    clauses: [{ field: 'estimateTokens', op: 'isEmpty', value: null }],
  };
  const estimated = (own: number | null, childSum: number | null): CardDto => ({
    ...card(null),
    tokens: { own, childSum, left: 0, unestimated: 0, sumOver: false },
  });

  test('reads the own estimate, which wins over the sum', () => {
    const values = fieldValuesOf(estimated(120_000, 750_000));
    expect(values.estimateTokens).toBe(120_000);
    expect(matches(over(100_000), values, caseFile.me)).toBe(true);
    expect(matches(over(200_000), values, caseFile.me)).toBe(false);
  });

  test('reads the sum when there is no own estimate', () => {
    const values = fieldValuesOf(estimated(null, 590_000));
    expect(values.estimateTokens).toBe(590_000);
    expect(matches(over(500_000), values, caseFile.me)).toBe(true);
  });

  test('is empty when nothing is estimated, and on a points card', () => {
    for (const dto of [estimated(null, null), card(null)]) {
      expect(matches(none, fieldValuesOf(dto), caseFile.me)).toBe(true);
      expect(matches(over(0), fieldValuesOf(dto), caseFile.me)).toBe(false);
    }
  });

  test('is empty on a BAU or Meeting card, as on the server', () => {
    for (const id of ['bau', 'meeting'] as const) {
      const dto = { ...estimated(5_000, null), type: { id, name: id } };
      expect(matches(none, fieldValuesOf(dto), caseFile.me)).toBe(true);
    }
  });
});

describe('checkCriteria estimate limit', () => {
  const estimate = (value: number): CriteriaJson => ({
    match: 'all',
    clauses: [{ field: 'estimateTokens', op: '=', value }],
  });

  test('checkCriteria_WhenEstimateIsAtTheLimit_ShouldAcceptIt', () => {
    expect(checkCriteria(estimate(999_000_000_000_000))).toEqual([]);
  });

  test('checkCriteria_WhenEstimateIsOverTheLimit_ShouldRefuseIt', () => {
    expect(checkCriteria(estimate(999_000_000_000_001))).toHaveLength(1);
  });
});
