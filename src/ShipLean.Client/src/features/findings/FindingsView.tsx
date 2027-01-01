import { useQuery } from '@tanstack/react-query';
import { ApiRequestError } from '@shiplean/core/api/client';
import { findingsKeys, getFindings } from '@shiplean/core/api/findings';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { FindingsContent } from './FindingsContent';
import { FindingsDisabled } from './FindingsDisabled';
import { FindingsHeader } from './FindingsHeader';
import { FindingsLoadError } from './FindingsLoadError';
import { findingsTestIds as ids } from './testIds';

export interface FindingsViewProps {
  project: ProjectDto;
  /** The one installation shown; null for all of them. */
  installation: string | null;
  onInstallation(installation: string | null): void;
}

export function FindingsView({ project, installation, onInstallation }: FindingsViewProps) {
  const view = useQuery({
    queryKey: findingsKeys.view(project.id, installation),
    queryFn: () => getFindings(project.id, installation),
    // Picking another installation keeps the last answer on screen until the new one is here.
    placeholderData: (previous, previousQuery) =>
      previousQuery?.queryKey[1] === project.id ? previous : undefined,
  });
  if (view.error instanceof ApiRequestError && view.error.code === 'findings_disabled') {
    return <FindingsDisabled projectKey={project.key} />;
  }
  // The last answer stays while the next one loads, faded and marked busy.
  const stale = view.isPlaceholderData;
  return (
    <div data-testid={ids.content} aria-busy={stale} className={stale ? 'opacity-60' : undefined}>
      <FindingsHeader view={view.data} />
      {view.data !== undefined ? (
        <FindingsContent
          view={view.data}
          installation={installation}
          onInstallation={onInstallation}
        />
      ) : view.isError ? (
        <FindingsLoadError onRetry={() => void view.refetch()} />
      ) : (
        <p className="m-0 p-4 text-ink-muted">Loading Findings…</p>
      )}
    </div>
  );
}
