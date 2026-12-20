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
    <>
      <div className="mb-4 flex flex-wrap items-baseline gap-x-3 gap-y-1">
        <h1 data-testid={ritualsTestIds.pageTitle} className="page-title m-0">
          Rituals
        </h1>
        <span
          data-testid={ritualsTestIds.pageSubtitle}
          className="text-[length:var(--text-md)] text-ink-muted"
        >
          Prompts an agent runs on a schedule
        </span>
      </div>
      <RitualsList {...ritualsList} />
    </>
  );
}
