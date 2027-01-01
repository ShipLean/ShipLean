import { describe, expect, it } from 'vitest';
import {
  hasNoWeeks,
  hasNoWeeksInRange,
  inSentence,
  quarterSpan,
  rangeOptions,
  unitOf,
} from './periodWords';

const none = { finished: null, soFar: null, quarterToDate: null, lastQuarter: null };

describe('periodWords', () => {
  it('unitOf_WhenCadenceIsWeeks_ShouldSayWeek', () => {
    expect(unitOf({ cadence: 'weeks' })).toBe('week');
    expect(rangeOptions('week').map(([, label]) => label)).toEqual([
      'Last 6 weeks',
      'This quarter',
      'Last quarter',
      'All weeks',
    ]);
  });

  it('quarterSpan_WhenOneSprint_ShouldKeepItsWords', () => {
    expect(quarterSpan('sprint', 1)).toBe('all 1 sprints in the quarter');
    expect(quarterSpan('week', 1)).toBe('the 1 week in the quarter');
    expect(quarterSpan('week', 13)).toBe('all 13 weeks in the quarter');
  });

  it('hasNoWeeks_WhenSprintsHaveNoHeadline_ShouldStayFalse', () => {
    expect(hasNoWeeks({ cadence: 'weeks', headline: none })).toBe(true);
    expect(hasNoWeeks({ cadence: 'sprints', headline: none })).toBe(false);
  });

  it('inSentence_WhenAWeek_ShouldReadAsAPhrase', () => {
    expect(inSentence('week', 'Week of 5 Oct')).toBe('the week of 5 Oct');
    expect(inSentence('sprint', 'Sprint 23')).toBe('Sprint 23');
  });

  it('hasNoWeeksInRange_WhenSprintsShowNone_ShouldStayFalse', () => {
    expect(hasNoWeeksInRange({ cadence: 'weeks', periods: [] })).toBe(true);
    expect(hasNoWeeksInRange({ cadence: 'sprints', periods: [] })).toBe(false);
  });
});
