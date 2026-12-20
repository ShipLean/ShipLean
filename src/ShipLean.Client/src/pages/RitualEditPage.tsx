import { useParams } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { RitualForm } from '../features/rituals/form/RitualForm';
import { RitualsDisabled } from '../features/rituals/RitualsDisabled';
import { useRitualForm } from '../features/rituals/ritualQueries';
import { isRitualNotFound, isRitualsDisabled } from '../features/rituals/ritualsErrors';
import { ritualsTestIds } from '../features/rituals/testIds';
import { NotFoundState } from './NotFoundState';
import { pageRouteIds } from './pageRouteIds';
import { ProjectScreen } from './ProjectScreen';
import { ritualFormSlots } from './ritualsSlots';

// A ritual's form. The page asks the form's own read, so it is one request, and adds the turned-off message and the not-found state; the form renders whatever the load state.
export function RitualEditPage() {
  const { ritualId = '' } = useParams();
  return (
    <ProjectScreen routeId={pageRouteIds.ritualEdit} testId={ritualsTestIds.ritualEditPage}>
      {(project) => <RitualEditBody project={project} ritualId={ritualId} />}
    </ProjectScreen>
  );
}

function RitualEditBody({ project, ritualId }: { project: ProjectDto; ritualId: string }) {
  const error = useRitualForm(project.id, ritualId).error;
  if (isRitualsDisabled(error)) return <RitualsDisabled />;
  if (isRitualNotFound(error)) return <NotFoundState />;
  const { ritualForm } = ritualFormSlots(project, ritualId, undefined);
  return (
    <div className="-m-4">
      <RitualForm {...ritualForm} />
    </div>
  );
}
