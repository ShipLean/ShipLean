import { describe, expect, it } from 'vitest';
import type { BacklogRowDto } from '@shiplean/core/api/views';
import { TOKEN_SAMPLES, withTokens } from '../../../components/estimate/ct/tokenSamples';
import { itemRow } from '../ct/fixtures';
import { shownOf, summarise } from './listSummary';

const done = { id: 'd', name: 'Done', category: 'completed' } as const;
const rows: BacklogRowDto[] = [
  itemRow({ key: 'SHIP-1', points: 5 }),
  itemRow({ key: 'SHIP-2', points: 8 }),
  itemRow({ key: 'SHIP-3', points: 13, state: done }),
];
const base = {
  one: 'item',
  many: 'items',
  withPoints: true,
  includeCompleted: false,
  narrowed: false,
};

describe('summarise', () => {
  it('Summarise_WhenCompletedRowsAreShown_ShouldLeaveTheirPointsOutOfOpen', () => {
    expect(summarise(rows, { ...base, includeCompleted: true })).toEqual({
      count: '3 items',
      detail: '13 pts open',
      note: '',
    });
  });
  it('Summarise_WhenCompletedHidden_ShouldSayCompletedHidden', () => {
    expect(summarise(rows, base).note).toBe('Completed hidden');
  });
  it('Summarise_WhenNarrowed_ShouldSayShowingNOfM', () => {
    expect(summarise(rows.slice(0, 2), { ...base, narrowed: true, whole: 14 }).note).toBe(
      'Showing 2 of 14',
    );
    expect(shownOf(rows.slice(0, 2), 14)).toEqual({ shown: 2, whole: 14 });
  });
  it('ShownOf_WhenNothingIsHidden_ShouldGiveNoCount', () => {
    expect(shownOf(rows, rows.length)).toBeUndefined();
  });
  it('Summarise_WhenOneRow_ShouldUseTheSingularNoun', () => {
    expect(summarise(rows.slice(0, 1), { ...base, one: 'Epic', many: 'Epics' }).count).toBe(
      '1 Epic',
    );
  });
});

const left = (key: string, tokens: number, over: Partial<BacklogRowDto> = {}) =>
  withTokens(itemRow({ key, ...over }), { ...TOKEN_SAMPLES.own, own: tokens, left: tokens });

describe('summarise in tokens', () => {
  const story = left('SHIP-1', 200_000);
  const tokenRows = [
    story,
    left('SHIP-2', 30_000),
    left('SHIP-3', 105_000),
    withTokens(itemRow({ key: 'SHIP-4' }), TOKEN_SAMPLES.none),
  ];

  it('Summarise_WhenRowsHaveTokens_ShouldSayWhatIsLeft', () => {
    expect(summarise(tokenRows, base).detail).toBe('335k tokens left');
  });
  it('Summarise_WhenNothingIsEstimated_ShouldSayAQuestionMark', () => {
    const none = ['SHIP-4', 'SHIP-5'].map((key) =>
      withTokens(itemRow({ key }), TOKEN_SAMPLES.none),
    );
    expect(summarise(none, base).detail).toBe('? tokens left');
  });
  it('Summarise_WhenEverythingEstimatedIsDone_ShouldSayNoneIsLeft', () => {
    const done = [
      withTokens(itemRow({ key: 'SHIP-1' }), { ...TOKEN_SAMPLES.own, left: 0 }),
      tokenRows[3],
    ];
    expect(summarise(done, base).detail).toBe('0 tokens left');
  });
  it('Summarise_WhenATokenListIsEmpty_ShouldNotSayPoints', () => {
    expect(summarise([], { ...base, unit: 'tokens' }).detail).toBe('0 tokens left');
  });
  it('Summarise_WhenTheUnitIsBehindTheRows_ShouldFollowTheRows', () => {
    expect(summarise(rows, { ...base, unit: 'tokens' }).detail).toContain('pts open');
  });
  it('Summarise_WhenTheLevelShowsNoEstimate_ShouldSayNothing', () => {
    expect(summarise(tokenRows, { ...base, withPoints: false }).detail).toBe('');
  });
});
