import type { EstimateUnit } from '@shiplean/core/api/estimates';
import type { CriteriaJson, Swatch, SwimlaneJson } from '@shiplean/core/api/persisted';
import { hiddenEstimateField } from '../../../../criteria/estimateUnit';

/** The fields a card can be dropped into a criteria lane for: the board writes the lane's `=` value onto the card. */
const DROP_FIELDS = ['priority', 'severity', 'points', 'estimateTokens', 'assignee', 'sprint'];

export const newLaneId = () => `lane-${crypto.randomUUID().slice(0, 8)}`;

/**
 * A criteria lane takes drops only when it has clauses and every one is `=` on a field the board can write, or says the
 * estimate is empty (a drop clears it), and none is on the other unit's estimate, which the store won't write; other lanes
 * always do. While sprints are off the sprint clauses are left out, and a lane with none left takes no drops. The twin of
 * the server's LaneWrites.
 */
export function acceptsDrops(lane: SwimlaneJson, unit: EstimateUnit, sprintsOn: boolean): boolean {
  if (lane.kind !== 'criteria') return true;
  const stored = lane.criteria?.clauses ?? [];
  const clauses = sprintsOn ? stored : stored.filter((c) => c.field !== 'sprint');
  const hidden = hiddenEstimateField(unit);
  return (
    clauses.length > 0 &&
    clauses.every((c) => c.field !== hidden) &&
    clauses.every(
      (c) =>
        (c.op === '=' && DROP_FIELDS.includes(c.field)) ||
        (c.op === 'isEmpty' && c.field === 'estimateTokens'),
    )
  );
}

export function blankLane(): SwimlaneJson {
  return { id: newLaneId(), name: 'New lane', colour: null, kind: 'manual', criteria: null };
}

export const replaceLane = (lanes: SwimlaneJson[], next: SwimlaneJson): SwimlaneJson[] =>
  lanes.map((l) => (l.id === next.id ? next : l));

export function moveLane(lanes: SwimlaneJson[], from: number, to: number): SwimlaneJson[] {
  if (from === to || from < 0 || to < 0 || from >= lanes.length || to >= lanes.length) return lanes;
  const next = [...lanes];
  const [lane] = next.splice(from, 1);
  next.splice(to, 0, lane);
  return next;
}

/** An empty clause list is no criteria at all: the lane keeps its kind and takes no cards until a clause is added. */
export const withCriteria = (lane: SwimlaneJson, criteria: CriteriaJson): SwimlaneJson => ({
  ...lane,
  criteria: criteria.clauses.length === 0 ? null : criteria,
});

export const withColour = (lane: SwimlaneJson, colour: Swatch | null): SwimlaneJson => ({
  ...lane,
  colour,
});
