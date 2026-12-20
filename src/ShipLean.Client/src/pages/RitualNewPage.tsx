import { useSearchParams } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { RitualForm } from '../features/rituals/form/RitualForm';
import { RitualsDisabled } from '../features/rituals/RitualsDisabled';
import { type RitualStarterId, useRitualForm } from '../features/rituals/ritualQueries';
import { isRitualsDisabled } from '../features/rituals/ritualsErrors';
import { ritualsTestIds } from '../features/rituals/testIds';
import { pageRouteIds } from './pageRouteIds';
import { ProjectScreen } from './ProjectScreen';
import { ritualFormSlots } from './ritualsSlots';

const starters: readonly RitualStarterId[] = [
  'dependencyCheck',
  'stalePullRequests',
  'backlogTidy',
];

// A new ritual (design/screens/ritual-form.light.png). ?starter= opens the form with one of the starter prompts. The page asks
// the form's own read to find rituals_disabled, so it is one request, not two.
export function RitualNewPage() {
  const [params] = useSearchParams();
  const starter = starters.find((id) => id === params.get('starter'));
  return (
    <ProjectScreen routeId={pageRouteIds.ritualNew} testId={ritualsTestIds.ritualNewPage}>
      {(project) => <RitualNewBody project={project} starter={starter} />}
    </ProjectScreen>
  );
}

function RitualNewBody({
  project,
  starter,
}: {
  project: ProjectDto;
  starter: RitualStarterId | undefined;
}) {
  const off = isRitualsDisabled(useRitualForm(project.id, undefined).error);
  if (off) return <RitualsDisabled />;
  const { ritualForm } = ritualFormSlots(project, undefined, starter);
  return (
    // The form's header bar and rail run edge to edge over the page's 16px gutter (design/screens/ritual-form.light.png).
    <div className="-m-4">
      <RitualForm {...ritualForm} />
    </div>
  );
}
