import { useNavigate, useParams, useSearchParams } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { RitualPageBody } from '../features/rituals/detail/RitualPageBody';
import { RitualsDisabled } from '../features/rituals/RitualsDisabled';
import { useRitual } from '../features/rituals/ritualQueries';
import { isRitualNotFound, isRitualsDisabled } from '../features/rituals/ritualsErrors';
import { ritualsTestIds } from '../features/rituals/testIds';
import { routePath } from '../routes';
import { NotFoundState } from './NotFoundState';
import { pageRouteIds } from './pageRouteIds';
import { ProjectScreen } from './ProjectScreen';

// One ritual and its runs (design/screens/ritual.light.png). The open run is in ?run=. The page adds the turned-off message and the not-found state; the body renders whatever the load state.
export function RitualPage() {
  const { ritualId = '' } = useParams();
  return (
    <ProjectScreen routeId={pageRouteIds.ritual} testId={ritualsTestIds.ritualPage}>
      {(project) => <RitualBody project={project} ritualId={ritualId} />}
    </ProjectScreen>
  );
}

function RitualBody({ project, ritualId }: { project: ProjectDto; ritualId: string }) {
  const [params] = useSearchParams();
  const navigate = useNavigate();
  const ritual = useRitual(project.id, ritualId);
  if (isRitualsDisabled(ritual.error)) return <RitualsDisabled />;
  if (isRitualNotFound(ritual.error)) return <NotFoundState />;
  const runId = params.get('run') ?? undefined;
  return (
    // The header bar and the rail run edge to edge over the page's 16px gutter (design/screens/ritual.light.png).
    <div className="-m-4">
      <RitualPageBody
        project={project}
        ritualId={ritualId}
        runId={runId}
        onRunChange={(next) =>
          void navigate(routePath('ritual', { key: project.key, ritualId }, { run: next }), {
            replace: true,
          })
        }
      />
    </div>
  );
}
