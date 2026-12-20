import { Link } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { routePath } from '../../../routes';
import { ritualsTestIds } from '../testIds';

// The note over the table of a project whose agent connection was removed (design/screens/rituals-blocked.light.png). Only the
// note: the table under it and the page's margin belong to RitualsList. Choosing a connection is an admin's job.
export function RitualsBlocked({
  project,
  canManage,
}: {
  project: ProjectDto;
  canManage: boolean;
}) {
  return (
    <div
      data-testid={ritualsTestIds.blocked}
      className="flex flex-wrap items-center gap-x-2.5 gap-y-2 rounded-md border border-l-[3px] border-edge border-l-caution bg-panel px-3 py-[9px] text-[length:var(--text-sm)] text-ink"
    >
      <span className="min-w-[220px] flex-1">
        <b className="font-semibold">Rituals can’t start.</b> This project has no agent connection.
        Runs that come due are listed as blocked, and nothing is deleted.
      </span>
      {canManage ? (
        <Link
          data-testid={ritualsTestIds.blockedAction}
          className="btn"
          to={routePath('projectSettings', { key: project.key, tab: 'general' })}
        >
          Choose a connection
        </Link>
      ) : null}
    </div>
  );
}
