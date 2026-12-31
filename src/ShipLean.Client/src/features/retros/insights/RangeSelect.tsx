import type { RetroRange } from '@shiplean/core/api/retrosApi';
import { useSprintsEnabled } from '../../shell/useSprintsEnabled';
import { retrosTestIds as ids } from '../testIds';

const SPRINT_RANGES = [
  { id: '6', label: 'Last 6 sprints' },
  { id: '3', label: 'Last 3 sprints' },
  { id: 'all', label: 'All sprints' },
] as const satisfies readonly { id: RetroRange; label: string }[];

const WEEK_RANGES = [
  { id: 'w6', label: 'Last 6 weeks' },
  { id: 'w12', label: 'Last 12 weeks' },
] as const satisfies readonly { id: RetroRange; label: string }[];

const ALL_RANGES: readonly { id: RetroRange; label: string }[] = [...SPRINT_RANGES, ...WEEK_RANGES];

interface RangeGroup {
  label: string;
  ranges: readonly { id: RetroRange; label: string }[];
}

const BY_WEEK: RangeGroup = { label: 'By week', ranges: WEEK_RANGES };
const RANGE_GROUPS: readonly RangeGroup[] = [
  { label: 'By sprint', ranges: SPRINT_RANGES },
  BY_WEEK,
];

/** The groups of ranges the select and the touch Range sheet list. Without sprints there is only By week. */
export const rangeGroups = (sprintsOn: boolean): readonly RangeGroup[] =>
  sprintsOn ? RANGE_GROUPS : [BY_WEEK];

/** A range's label, such as "Last 6 sprints". */
export const rangeLabel = (range: RetroRange): string =>
  ALL_RANGES.find((r) => r.id === range)?.label ?? '';

/**
 * The range as the address spells it; anything it doesn't know is the default, the last 6 sprints. Without sprints only
 * the week ranges are known and the default is 6 weeks; the address keeps its sprint range for when they are back.
 */
export function rangeOf(value: string | null, sprintsOn = true): RetroRange {
  const known = sprintsOn ? ALL_RANGES : WEEK_RANGES;
  return known.find((r) => r.id === value)?.id ?? (sprintsOn ? '6' : 'w6');
}

/** The range select: by sprint or by week, and by week only without sprints. */
export function RangeSelect({
  range,
  onChange,
}: {
  range: RetroRange;
  onChange: (range: RetroRange) => void;
}) {
  const sprintsOn = useSprintsEnabled();
  return (
    <select
      data-testid={ids.retroInsightsRange}
      aria-label="Range"
      value={range}
      className="rounded-control border border-edge bg-panel px-2 py-1 text-[length:var(--text-sm)]"
      onChange={(event) => onChange(rangeOf(event.target.value))}
    >
      {rangeGroups(sprintsOn).map((group) => (
        <optgroup key={group.label} label={group.label}>
          {group.ranges.map((r) => (
            <option key={r.id} value={r.id}>
              {r.label}
            </option>
          ))}
        </optgroup>
      ))}
    </select>
  );
}
