import type { FeatureDemoDto } from '@shiplean/core/api/featureDemos';
import { StateDot } from '../../components/StateDot';
import { TypeIcon } from '../../components/TypeIcon';
import { useTouchShell } from '../../touch/useTouchShell';
import { featureDemoTestIds as ids } from './testIds';

/**
 * The Feature the demo is of: its title, state and how it went. A fact the server has no value for is left out. On a
 * phone there is no bar, and only when it finished and how long it took.
 */
export function FeatureDemoHeader({ demo }: { demo: FeatureDemoDto }) {
  const { touch } = useTouchShell();
  const { finishedLabel, builtInLabel } = demo;
  if (touch) {
    const facts = [
      finishedLabel === null ? null : `Finished ${finishedLabel}`,
      builtInLabel === null ? null : `built in ${builtInLabel}`,
    ].filter((fact) => fact !== null);
    return (
      <header className="mb-3 grid gap-1">
        <div className="flex items-start gap-2">
          <TypeIcon type="feature" />
          <h1
            data-testid={ids.featureDemoTitle}
            className="m-0 min-w-0 text-[length:var(--text-lg)] font-semibold [overflow-wrap:anywhere]"
          >
            {demo.featureTitle}
          </h1>
        </div>
        {facts.length > 0 && (
          <p
            data-testid={ids.featureDemoFacts}
            className="m-0 text-[length:var(--text-sm)] text-ink-muted"
          >
            {facts.join(' · ')}
          </p>
        )}
      </header>
    );
  }
  return (
    <header className="-mx-4 -mt-4 mb-4 grid gap-2 border-b border-edge bg-panel px-4 py-3">
      <div className="flex flex-wrap items-center gap-2">
        <TypeIcon type="feature" />
        <span className="text-[length:var(--text-sm)] text-ink-muted">{demo.featureKey}</span>
        <h1
          data-testid={ids.featureDemoTitle}
          className="m-0 min-w-0 text-[length:var(--text-lg)] font-semibold [overflow-wrap:anywhere]"
        >
          {demo.featureTitle}
        </h1>
        <StateDot category={demo.state.category} name={demo.state.name} />
      </div>
      <div
        data-testid={ids.featureDemoFacts}
        className="flex flex-wrap gap-x-4 gap-y-1 text-[length:var(--text-sm)]"
      >
        {finishedLabel !== null && (
          <span>
            Finished <b className="font-semibold">{finishedLabel}</b>
          </span>
        )}
        {builtInLabel !== null && (
          <span>
            Built in <b className="font-semibold">{builtInLabel}</b>
          </span>
        )}
        <span>
          <b className="font-semibold">{demo.closed}</b> of{' '}
          <b className="font-semibold">{demo.total}</b> stories and bugs closed
        </span>
      </div>
    </header>
  );
}
