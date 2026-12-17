import { useSearchParams } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { useDesignMockups } from '../designQueries';
import { designTestIds } from '../testIds';
import { MockupRow } from './MockupRow';
import { MockupsToolbar } from './MockupsToolbar';
import { parseMockupsLabel, withMockupsLabel } from './mockupsAddress';

/** Design › Mock-ups: the label filter (kept in `?label=`), one row per Feature with marked files, and a footer line. */
export function DesignMockupsList({ project }: { project: ProjectDto }) {
  const mockups = useDesignMockups(project.id);
  const [params, setParams] = useSearchParams();
  if (mockups.data === undefined) return null;
  const label = parseMockupsLabel(params);
  const rows = mockups.data.features.filter((feature) => label === null || feature.label === label);
  return (
    <div className="flex flex-col">
      <MockupsToolbar
        counts={mockups.data.counts}
        label={label}
        onLabel={(next) => setParams(withMockupsLabel(params, next))}
      />
      <div className="flex flex-col gap-3 p-4">
        {rows.length === 0 ? (
          <p data-testid={designTestIds.listEmpty} className="m-0 text-ink-muted">
            No mock-ups yet. Attach a picture or an HTML page to a Feature and mark it as a screen
            mock-up.
          </p>
        ) : (
          <section className="overflow-hidden rounded-panel border border-edge bg-panel">
            {rows.map((feature) => (
              <MockupRow key={feature.id} projectKey={project.key} feature={feature} />
            ))}
          </section>
        )}
        <p
          data-testid={designTestIds.listFooter}
          className="m-0 text-[length:var(--text-xs)] text-ink-muted"
        >
          The label is the Feature’s state. To add one, attach a picture or an HTML page to a
          Feature and mark it as a screen mock-up.
        </p>
      </div>
    </div>
  );
}
