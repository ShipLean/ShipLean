import { inspectionMetricsTestIds as ids } from './testIds';

/** A range with no week in it, in a project that has some: its empty numbers must not read as "no bugs". */
export function NoWeeksInRange() {
  return (
    <p data-testid={ids.noWeeksInRange} className="panel m-0 p-6 text-ink-muted">
      No weeks in this range
    </p>
  );
}
