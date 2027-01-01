import type { FindingsViewDto } from '@shiplean/core/api/findings';
import { findingsTestIds as ids } from './testIds';

// The band under the top bar: the title, then the period, the installations and the people. On a phone the top bar names
// the screen, so the line stands alone; with nothing to say there, the band goes too.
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
      className={`flex flex-wrap items-baseline gap-x-3.5 gap-y-2.5 border-b border-edge bg-panel px-4 py-3 ${line === null ? 'phone:hidden' : ''}`}
    >
      <h1 data-testid={ids.title} className="page-title m-0 phone:hidden">
        Findings
      </h1>
      {line === null ? null : (
        <span className="text-[length:var(--text-sm)] text-ink-muted">{line}</span>
      )}
    </header>
  );
}
