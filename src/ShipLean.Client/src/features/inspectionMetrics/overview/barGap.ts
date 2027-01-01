import type { PeriodUnit } from '../periodWords';

// The card's little bars keep a gap between them only while there is room: years of weeks would be all gap. Sprints keep
// theirs whatever their number.
const MOST_GAPPED_WEEKS = 60;

export const barGap = (bars: number, unit: PeriodUnit) =>
  unit === 'week' && bars > MOST_GAPPED_WEEKS ? 'gap-0' : 'gap-1';
