import { useSearchParams } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { RitualForm } from '../features/rituals/form/RitualForm';
import { RitualsDisabled } from '../features/rituals/RitualsDisabled';
import { type RitualStarterId, useRituals } from '../features/rituals/ritualQueries';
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

// A new ritual (design/screens/ritual-form.light.png). ?starter= opens the form with one of the starter prompts.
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
  const off = isRitualsDisabled(useRituals(project.id).error);
  if (off) return <RitualsDisabled />;
  const { ritualForm } = ritualFormSlots(project, undefined, starter);
  return (
    <>
      <h1 className="page-title mb-4">New ritual</h1>
      <RitualForm {...ritualForm} />
    </>
  );
}
