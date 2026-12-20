import type { ProjectDto } from '@shiplean/core/api/projects';
import { RitualsDisabled } from '../features/rituals/RitualsDisabled';
import { RitualsList } from '../features/rituals/list/RitualsList';
import { useRituals } from '../features/rituals/ritualQueries';
import { isRitualsDisabled } from '../features/rituals/ritualsErrors';
import { ritualsTestIds } from '../features/rituals/testIds';
import { pageRouteIds } from './pageRouteIds';
import { ProjectScreen } from './ProjectScreen';
import { ritualsSlots } from './ritualsSlots';

// The project's rituals (design/screens/rituals.light.png). The list renders whatever the load state; the page adds the
// turned-off message when the API refuses with rituals_disabled (the list is the read it asks).
export function RitualsPage() {
  return (
    <ProjectScreen routeId={pageRouteIds.rituals} testId={ritualsTestIds.ritualsPage}>
      {(project) => <RitualsBody project={project} />}
    </ProjectScreen>
  );
}

function RitualsBody({ project }: { project: ProjectDto }) {
  const { ritualsList } = ritualsSlots(project);
  const off = isRitualsDisabled(useRituals(project.id).error);
  if (off) return <RitualsDisabled />;
  return (
    // The list's header bar runs edge to edge over the page's 16px gutter (design/screens/rituals.light.png).
    <div className="-m-4">
      <RitualsList {...ritualsList} />
    </div>
  );
}
