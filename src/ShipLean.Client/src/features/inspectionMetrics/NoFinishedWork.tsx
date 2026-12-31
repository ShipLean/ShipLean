import { inspectionMetricsTestIds as ids } from './testIds';

/** A view of weeks in a project where no work has ended yet: there is no week to count in. */
export function NoFinishedWork() {
  return (
    <p data-testid={ids.noWork} className="panel m-0 p-6 text-ink-muted">
      No finished work yet. Weeks show here once a task ends.
    </p>
  );
}
