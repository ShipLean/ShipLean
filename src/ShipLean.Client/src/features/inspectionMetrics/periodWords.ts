import type { InspectionMetricsViewDto, InspectionRange } from '@shiplean/core/api/views';

// The words Inspection uses for a period. They follow the reply's cadence, never the project setting, so the page says what
// its numbers are.
export type PeriodUnit = 'sprint' | 'week';

export const unitOf = (view: Pick<InspectionMetricsViewDto, 'cadence'>): PeriodUnit =>
  view.cadence === 'weeks' ? 'week' : 'sprint';

/** A period's name inside a sentence: "in the week of 5 Oct". A sprint's name is its own. */
export const inSentence = (unit: PeriodUnit, name: string) =>
  unit === 'week' ? `the ${name.charAt(0).toLowerCase()}${name.slice(1)}` : name;

/** What a quarter's roll-up row covers. A quarter has many sprints, but a new one can have a single week. */
export const quarterSpan = (unit: PeriodUnit, count: number) =>
  unit === 'week' && count === 1
    ? 'the 1 week in the quarter'
    : `all ${count} ${unit}s in the quarter`;

/**
 * A view's one column. Weeks can make a table hundreds of columns wide, or a narrow window can't take its cells: the
 * column stays the window's width, so charts draw to it and tables scroll on their own.
 */
export const viewColumn = (unit: PeriodUnit) =>
  unit === 'week' ? 'grid grid-cols-[minmax(0,1fr)] gap-3' : 'grid gap-3';

/** The heading of a column that names a period. */
export const columnOf = (unit: PeriodUnit) => (unit === 'week' ? 'Week' : 'Sprint');

/** What a running period says after its name or dates: a week is "so far", a sprint "still running" in its header. */
export const runningOf = (unit: PeriodUnit) => (unit === 'week' ? 'so far' : 'still running');

export const rangeOptions = (unit: PeriodUnit): readonly (readonly [InspectionRange, string])[] => [
  ['last6', `Last 6 ${unit}s`],
  ['quarter', 'This quarter'],
  ['lastQuarter', 'Last quarter'],
  ['all', `All ${unit}s`],
];

/**
 * Weeks start at the first measured work, so a project with none has no week at all, finished or running. Its quality then
 * reads 0, which is not "no bugs". A project with sprints off and work outside the range still has a headline week.
 */
export const hasNoWeeks = (view: Pick<InspectionMetricsViewDto, 'cadence' | 'headline'>) =>
  view.cadence === 'weeks' && view.headline.finished === null && view.headline.soFar === null;

/** A range can hold no week in a project that has some: last quarter, when measured work began in this one. */
export const hasNoWeeksInRange = (view: Pick<InspectionMetricsViewDto, 'cadence' | 'periods'>) =>
  view.cadence === 'weeks' && view.periods.length === 0;
