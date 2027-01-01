// How a chart of weeks fits its labels. Ten years is 520 columns, most under 2 px wide, so only every step-th one is
// labelled, counted back from the newest. Sprint charts don't use this: they label every column.

/** Under this width a column has no room for "12 tasks · so far", so the running week reads just "so far". */
export const COMPACT_COLUMN = 90;
/** Under this width columns drop the gap between them and bars fill them. */
export const DENSE_COLUMN = 24;

export interface WeekColumns {
  /** The width of one column in px. */
  column: number;
  compact: boolean;
  dense: boolean;
  /** Whether column `index` is labelled: the newest always is. */
  labelled(index: number): boolean;
}

/** Under this width the newest label is pushed in from the edge, so the others need that much more room. */
const PUSHED_COLUMN = 36;
const PUSH = 24;

/** `room` is the px between two labels' centres that keeps them apart. */
export function weekColumns(count: number, width: number, room: number): WeekColumns {
  const column = width / Math.max(1, count);
  const needed = column < PUSHED_COLUMN ? room + PUSH : room;
  const step = Math.max(1, Math.ceil(needed / column));
  return {
    column,
    compact: column < COMPACT_COLUMN,
    dense: column < DENSE_COLUMN,
    labelled: (index) => (count - 1 - index) % step === 0,
  };
}

/** More quarters than this and a week's day and month could be any year's, so the axis names the quarter instead. */
const QUARTERS_NAMED_BY_DATE = 4;

/** Whether an axis of weeks names quarters rather than each week's day and month. */
export const namesByQuarter = (
  weeks: WeekColumns | null,
  periods: readonly { quarter: string }[],
) =>
  weeks?.compact === true &&
  new Set(periods.map((period) => period.quarter)).size > QUARTERS_NAMED_BY_DATE;
