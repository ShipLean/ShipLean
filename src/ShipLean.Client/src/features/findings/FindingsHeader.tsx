import type { FindingsViewDto } from '@shiplean/core/api/findings';
import { findingsTestIds as ids } from './testIds';

// The band under the top bar: the title, then the period, the installations and the people. On a phone the top bar names
// the screen, so the title is for screen readers only and the line stands alone; with no line, the band takes no room.
export function FindingsHeader({ view }: { view: FindingsViewDto | undefined }) {
  const line =
    view === undefined || view.empty
      ? null
      : [view.periodLabel, view.installationsLabel, view.activePeopleLabel]
          .filter((part) => part !== null)
          .join(' · ');
  return (
    <header
      data-testid={ids.header}
      className={`flex flex-wrap items-baseline gap-x-3.5 gap-y-2.5 border-b border-edge bg-panel px-4 py-3 ${line === null ? 'phone:border-0 phone:p-0' : ''}`}
    >
      <h1 data-testid={ids.title} className="page-title m-0 phone:sr-only">
        Findings
      </h1>
      {line === null ? null : (
        <span className="min-w-0 text-[length:var(--text-sm)] text-ink-muted [overflow-wrap:anywhere]">
          {line}
        </span>
      )}
    </header>
  );
}
