import type { ReactNode } from 'react';
import type { DesignSystemDto } from '@shiplean/core/api/design';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { isDesignDisabled } from '../designErrors';
import { useDesignSystem } from '../designQueries';
import { DesignOff } from '../DesignOff';
import { designTestIds } from '../testIds';
import { ReadAgainButton } from './ReadAgainButton';
import { SourceBar } from './SourceBar';
import { StaleNote } from './StaleNote';
import { SystemStateCard } from './SystemStateCard';

// What both Design pages share: loads the system, draws the source bar (with `right` on its right when there is a
// system) and the stale note, and the card for an answer with no system. `children` is drawn only when there is one.
export function DesignSystemFrame({
  project,
  right,
  children,
}: {
  project: ProjectDto;
  right?: ReactNode;
  children: (design: DesignSystemDto) => ReactNode;
}) {
  const query = useDesignSystem(project.id);
  if (isDesignDisabled(query.error)) return <DesignOff />;
  if (query.data === undefined) {
    return query.isError ? (
      <div className="flex items-center gap-3 p-4">
        <p data-testid={designTestIds.frameError} className="m-0 text-sm">
          This page can’t be loaded right now.
        </p>
        <button
          type="button"
          className="btn"
          data-testid={designTestIds.frameRetry}
          onClick={() => void query.refetch()}
        >
          Retry
        </button>
      </div>
    ) : null;
  }
  const design = query.data;
  const hasSystem = design.system !== null;
  const barRight = hasSystem ? (
    right
  ) : design.status === 'noManifest' || design.status === 'broken' ? (
    <ReadAgainButton projectId={project.id} />
  ) : null;
  return (
    <div className="-m-4 flex flex-1 flex-col">
      <SourceBar design={design} right={barRight} />
      {hasSystem && design.status !== 'ok' ? <StaleNote design={design} /> : null}
      {hasSystem ? children(design) : <SystemStateCard project={project} design={design} />}
    </div>
  );
}
