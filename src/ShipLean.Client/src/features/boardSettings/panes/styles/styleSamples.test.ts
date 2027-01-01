import { expect, test } from 'vitest';
import type { BoardLevel } from '@shiplean/core/api/boards';
import type { BoardSettingsJson, StyleRuleJson } from '@shiplean/core/api/persisted';
import { previewCard, sampleRuleValues } from '../fields/samplePreview';
import { sampleOutcomes, styledOutcome, unpreviewableRules, type Viewer } from './styleSamples';

const viewer: Viewer = {
  id: 'user-me',
  name: 'Joel Dickson',
  initials: 'JD',
  avatarColour: '#2563eb',
  photoUrl: null,
};

const rule = (
  id: string,
  field: string,
  op: string,
  value: string | number | null = null,
  enabled = true,
): StyleRuleJson => ({
  id,
  name: id,
  enabled,
  colour: 'danger',
  bold: false,
  italic: false,
  underline: false,
  criteria: {
    match: 'all',
    clauses: [{ field, op, value }],
  } as StyleRuleJson['criteria'],
});

const settings = (
  styleRules: StyleRuleJson[],
  tagColours: BoardSettingsJson['tagColours'] = [],
): BoardSettingsJson => ({
  columns: [],
  swimlanes: [],
  cardFields: [],
  styleRules,
  tagColours,
  annotations: { tasks: true, stories: true, bugs: true, features: true },
  cardReordering: null,
  transitions: [],
});

const outcome = (s: BoardSettingsJson, key: string, level: BoardLevel = 'stories') =>
  sampleOutcomes(s, level, viewer).find((o) => o.card.key === key)!;

test('sampleOutcomes_WhenTwoRulesMatch_ShouldStyleByTheFirst', () => {
  const s = settings([
    rule('blocked', 'tags', 'contains', 'Blocked'),
    rule('urgent', 'priority', '=', 1),
  ]);
  const result = outcome(s, 'KEY-129');
  expect(result.matched.map((r) => r.id)).toEqual(['blocked', 'urgent']);
  expect(result.card.styleRuleId).toBe('blocked');
});

test('sampleOutcomes_WhenRulesAreReordered_ShouldStyleByTheNewFirst', () => {
  const s = settings([
    rule('urgent', 'priority', '=', 1),
    rule('blocked', 'tags', 'contains', 'Blocked'),
  ]);
  expect(outcome(s, 'KEY-129').card.styleRuleId).toBe('urgent');
});

test('sampleOutcomes_WhenFirstRuleIsDisabled_ShouldFallToTheNext', () => {
  const s = settings([
    rule('blocked', 'tags', 'contains', 'Blocked', false),
    rule('urgent', 'priority', '=', 1),
  ]);
  expect(outcome(s, 'KEY-129').card.styleRuleId).toBe('urgent');
});

test('sampleOutcomes_WhenNoRuleMatches_ShouldLeaveTheCardPlain', () => {
  const s = settings([rule('spike', 'tags', 'contains', 'Spike')]);
  expect(outcome(s, 'KEY-141').card.styleRuleId).toBeNull();
});

test('sampleOutcomes_WhenClauseIsHalfTyped_ShouldMatchNothing', () => {
  const s = settings([rule('blank', 'priority', '<>', '')]);
  expect(outcome(s, 'KEY-129').matched).toEqual([]);
});

test('sampleOutcomes_ShouldColourTagsFromTagColours', () => {
  const s = settings([], [{ tag: 'Blocked', colour: 'warn' }]);
  expect(outcome(s, 'KEY-129').card.tags).toEqual([
    { name: 'Blocked', colour: 'warn' },
    { name: 'Security', colour: null },
  ]);
});

test('sampleOutcomes_WhenTagColoursDifferInCase_ShouldUseTheFirstEntry', () => {
  const s = settings(
    [],
    [
      { tag: 'blocked', colour: 'ok' },
      { tag: 'Blocked', colour: 'warn' },
    ],
  );
  expect(outcome(s, 'KEY-129').card.tags[0]).toEqual({ name: 'Blocked', colour: 'ok' });
});

test.each([
  ['changedBy', 'isNotEmpty', null],
  ['createdBy', 'isNotEmpty', null],
  ['changedAt', '>', '2026-01-01T00:00:00Z'],
  ['createdAt', '>', '2026-01-01T00:00:00Z'],
])('sampleOutcomes_WhenRuleReads_%s_ShouldMatchEverySample', (field, op, value) => {
  const s = settings([rule('r', field, op, value)]);
  expect(sampleOutcomes(s, 'stories', viewer).map((o) => o.card.styleRuleId)).toEqual([
    'r',
    'r',
    'r',
    'r',
  ]);
});

test('sampleOutcomes_WhenCreatedAtIsCompared_ShouldUseTheSampleDate', () => {
  const after = settings([rule('r', 'createdAt', '>', '2026-09-01T00:00:00Z')]);
  const before = settings([rule('r', 'createdAt', '<', '2026-09-01T00:00:00Z')]);
  expect(outcome(after, 'KEY-129').matched).toHaveLength(1);
  expect(outcome(before, 'KEY-129').matched).toEqual([]);
});

test('sampleOutcomes_WhenRuleIsAssigneeIsMe_ShouldMatchTheCardAssignedToTheViewer', () => {
  const s = settings([rule('mine', 'assignee', '=', '@me')]);
  const matched = sampleOutcomes(s, 'stories', viewer).filter((o) => o.matched.length > 0);
  expect(matched.map((o) => o.card.key)).toEqual(['KEY-129']);
  expect(matched[0].card.assignee?.id).toBe('user-me');
});

test('sampleOutcomes_WhenRuleReadsSeverity_ShouldMatchTheBug', () => {
  const s = settings([rule('sev', 'severity', '=', 2)]);
  expect(
    sampleOutcomes(s, 'stories', viewer).flatMap((o) => (o.matched.length ? [o.card.key] : [])),
  ).toEqual(['KEY-160']);
});

test.each([
  ['stories', ['story', 'action', 'bug', 'story']],
  ['features', ['feature', 'feature', 'feature', 'feature']],
  ['epics', ['epic', 'epic', 'epic', 'epic']],
] as const)('sampleOutcomes_WhenBoardIs_%s_ShouldSampleItsTypes', (level, types) => {
  const s = settings([rule('r', 'type', '=', types[0])]);
  const result = sampleOutcomes(s, level, viewer);
  expect(result.map((o) => o.card.type.id)).toEqual(types);
  expect(result[0].matched).toHaveLength(1);
});

test('unpreviewableRules_WhenRuleReadsOriginalSystem_ShouldNameIt', () => {
  const s = settings([rule('r', 'originalSystem', 'isEmpty'), rule('p', 'priority', '=', 1)]);
  expect(unpreviewableRules(s).map((u) => [u.rule.id, u.fields])).toEqual([
    ['r', ['originalSystem']],
  ]);
});

test('sampleOutcomes_WhenTokens_ShouldGiveEverySampleTokensAndNoPoints', () => {
  const draft = settings([rule('big', 'estimateTokens', '>', 100_000)]);

  const outcomes = sampleOutcomes(draft, 'stories', viewer, 'tokens');

  expect(outcomes.map((o) => o.card.tokens?.own)).toEqual([120_000, 30_000, 20_000, 60_000]);
  expect(outcomes.map((o) => o.card.points)).toEqual([null, null, null, null]);
  expect(outcomes.map((o) => o.card.styleRuleId)).toEqual(['big', null, null, null]);
});

test('sampleOutcomes_WhenPoints_ShouldGiveNoTokens', () => {
  const outcomes = sampleOutcomes(settings([]), 'stories', viewer);

  expect(outcomes.map((o) => o.card.tokens ?? null)).toEqual([null, null, null, null]);
});

test('sampleOutcomes_WhenTokensAndARuleReadsPoints_ShouldStillMatchTheStoredPoints', () => {
  const s = settings([rule('big', 'points', '>', 5)]);
  const outcomes = sampleOutcomes(s, 'stories', viewer, 'tokens');
  expect(outcomes.map((o) => o.card.styleRuleId)).toEqual(['big', null, null, null]);
  expect(outcomes.map((o) => o.card.points)).toEqual([null, null, null, null]);
});

const plainFeature = {
  type: 'feature' as const,
  showKey: true,
  showAssignee: true,
  showTags: true,
  showPoints: true,
  showEmptyFields: false,
  extraFields: [],
};

test('previewCard_WhenTokensAndARuleReadsPoints_ShouldStillMatchThePreviewSample', () => {
  const s = settings([rule('big', 'points', '>', 5)]);
  const card = previewCard(plainFeature, 'tokens');
  const { card: styled } = styledOutcome(card, sampleRuleValues('feature', 2), s, viewer.id);
  expect(styled.points).toBeNull();
  expect(styled.styleRuleId).toBe('big');
});

test('sampleOutcomes_WhenSprintsOffAndARuleIsOnlyAboutTheSprint_ShouldMatchNothing', () => {
  const s = settings([rule('backlog', 'sprint', 'isEmpty')]);
  const matched = (sprintsOn: boolean) =>
    sampleOutcomes(s, 'stories', viewer, 'points', sprintsOn).filter((o) => o.matched.length > 0);

  expect(matched(true).length).toBeGreaterThan(0);
  expect(matched(false)).toEqual([]);
});
