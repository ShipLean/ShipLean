import { useSearchParams } from 'react-router-dom';
import type { DesignSystemDto } from '@shiplean/core/api/design';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { designTestIds } from '../testIds';
import { AgentRail } from './AgentRail';
import { CheckRow } from './CheckRow';
import { LookPanel } from './LookPanel';
import { TierButtons } from './TierButtons';
import { chosenTier } from './overviewTier';

const heading = 'text-[length:var(--text-xs)] font-semibold text-ink-muted';

// What the product looks like, the tier its repository has earned, and what to do about each gap.
export function DesignOverview({
  project,
  design,
}: {
  project: ProjectDto;
  design: DesignSystemDto;
}) {
  const [params, setParams] = useSearchParams();
  const system = design.system;
  if (system === null || design.source === null) return null;
  const tier = chosenTier(system.tiers, params.get('tier'));
  const choose = (id: string) =>
    setParams(
      (current) => {
        const next = new URLSearchParams(current);
        next.set('tier', id);
        return next;
      },
      { replace: true },
    );
  return (
    <div
      data-testid={designTestIds.overviewBody}
      className="grid min-w-0 flex-1 grid-cols-[minmax(0,1fr)_280px] touch:grid-cols-1"
    >
      <div className="grid min-w-0 content-start gap-4 p-4 touch:gap-3 touch:p-3">
        <LookPanel system={system} />
        <div className="flex flex-wrap items-baseline gap-x-2.5 gap-y-1">
          <b data-testid={designTestIds.headline} className="text-lg font-semibold">
            {system.tierLabel}
          </b>
          <span className="text-ink-muted touch:basis-full">{system.headline}</span>
        </div>
        <TierButtons tiers={system.tiers} chosen={tier.id} onChoose={choose} />
        <section className="overflow-hidden rounded-md border border-edge bg-panel">
          <header className="flex min-h-9 items-center gap-2 border-b border-edge px-3 py-1">
            <h2 className="m-0 text-base font-semibold">{`${tier.id} ${tier.name}`}</h2>
            <span className="text-[length:var(--text-xs)] text-ink-muted">
              {`${tier.passed} of ${tier.checks.length} checks pass`}
            </span>
          </header>
          <div
            aria-hidden="true"
            className="grid grid-cols-[44px_170px_110px_minmax(0,1fr)_auto] gap-x-2 border-b border-edge px-3 py-2 touch:hidden"
          >
            <span className={heading}>#</span>
            <span className={heading}>Check</span>
            <span className={heading}>Result</span>
            <span className={heading}>What ShipLean found</span>
            <span />
          </div>
          {tier.checks.map((check) => (
            <CheckRow
              key={check.id}
              check={check}
              projectId={project.id}
              projectKey={project.key}
            />
          ))}
        </section>
      </div>
      <AgentRail projectKey={project.key} system={system} source={design.source} />
    </div>
  );
}
