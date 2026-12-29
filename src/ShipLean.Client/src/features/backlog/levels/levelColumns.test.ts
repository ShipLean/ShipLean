import { expect, test } from 'vitest';
import { columnsIn, columnsOf } from './levelColumns';

test.each(['features', 'epics'] as const)(
  'columnsOf_WhenLevelIs%s_ShouldLabelProgressWithTheTypesItCounts',
  (level) => {
    const progress = columnsOf(level).find((column) => column.id === 'progress');
    expect(progress?.label).toBe('Progress (stories, bugs and Action items)');
  },
);

test.each(['features', 'epics'] as const)(
  'columnsIn_WhenLevelIs%sInTokens_ShouldHeadThePointsColumnEstimate',
  (level) => {
    const points = (unit: 'points' | 'tokens') =>
      columnsIn(columnsOf(level), unit).find((column) => column.id === 'points')?.label;
    expect(points('tokens')).toBe('Estimate');
    expect(points('points')).toBe('Pts');
  },
);
