import { useSearchParams } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { useDesignMockups } from '../designQueries';
import { designTestIds } from '../testIds';
import { useDesignReviewOn } from '../../feature/mockups/useDesignReviewOn';
import { MockupRow } from './MockupRow';
import { MockupsToolbar } from './MockupsToolbar';
import { parseMockupsLabel, withMockupsLabel } from './mockupsAddress';

/** Design › Mock-ups: the label filter (kept in `?label=`), one row per Feature with marked files, and a footer line. */
export function DesignMockupsList({ project }: { project: ProjectDto }) {
  const mockups = useDesignMockups(project.id);
  const reviewOn = useDesignReviewOn({ id: project.id });
  const [params, setParams] = useSearchParams();
  if (mockups.data === undefined) return null;
  // A ?label= with no rows under it (it has no filter button) falls back to All, so the filter and the list agree.
  const asked = parseMockupsLabel(params);
  const label = asked !== null && mockups.data.counts[asked] > 0 ? asked : null;
  const rows = mockups.data.features.filter((feature) => label === null || feature.label === label);
  return (
    <div className="-m-4 flex flex-col">
      <MockupsToolbar
        counts={mockups.data.counts}
        reviewOn={reviewOn}
        label={label}
        onLabel={(next) => setParams(withMockupsLabel(params, next))}
      />
      <div className="flex flex-col gap-3 p-4 touch:p-3">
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
          Feature and mark it as a screen mock-up{reviewOn ? ' or as a design to review' : ''}.
        </p>
      </div>
    </div>
  );
}
